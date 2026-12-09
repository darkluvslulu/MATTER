using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Matter.Contracts;
using Xunit;

namespace Matter.Telemetry.Tests;

public sealed class ProcessSnapshotTests
{
    private sealed class FakeEnumerator : IProcessEnumerator
    {
        public List<ProcessSnapshotEntry> Current { get; set; } = [];

        public ProcessSnapshot Capture() => new([.. Current], 0);
    }

    private sealed class Capture : ITelemetryIngress
    {
        public List<TelemetryEvent> Events { get; } = [];

        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
        {
            Events.Add(telemetryEvent);
            return true;
        }
    }

    private static (ProcessSnapshotCollector C, FakeEnumerator E, CollectorContext X, Capture I) Setup(ProcessSnapshotOptions? o = null)
    {
        var e = new FakeEnumerator();
        var c = new ProcessSnapshotCollector(e, o);
        var i = new Capture();
        var x = new CollectorContext(c.Descriptor, Guid.NewGuid(), i, new ManualTimeProvider(), new InMemoryCheckpointStore());
        return (c, e, x, i);
    }

    private static ProcessSnapshotEntry P(int pid, int startSeconds, int? ppid = null, string? path = null)
        => new(pid, Make.Base.AddSeconds(startSeconds), ppid, path);

    [Fact]
    public void Baseline_option_reports_existing_processes_marked_as_baseline()
    {
        var (c, e, x, i) = Setup(new ProcessSnapshotOptions { EmitBaseline = true });
        e.Current = [P(1, -500), P(2, -400, 1)];
        Assert.Equal(2, c.Poll(x));
        Assert.All(i.Events, ev => Assert.True(Assert.IsType<ProcessStartedPayload>(ev.Payload).IsBaseline));
        e.Current = [P(1, -500), P(2, -400, 1), P(3, -1, 2)];
        c.Poll(x);
        Assert.False(Assert.IsType<ProcessStartedPayload>(i.Events[^1].Payload).IsBaseline);
    }

    [Fact]
    public void Events_beyond_the_per_poll_cap_are_deferred_not_lost()
    {
        var (c, e, x, i) = Setup(new ProcessSnapshotOptions { EmitBaseline = true, MaxEventsPerPoll = 3 });
        e.Current = [P(1, -100), P(2, -100), P(3, -100), P(4, -100), P(5, -100), P(6, -100), P(7, -100)];
        var total = 0;
        for (var n = 0; n < 5; n++)
        {
            total += c.Poll(x);
        }

        Assert.Equal(7, total);
        Assert.Equal(7, i.Events.Select(ev => ((ProcessStartedPayload)ev.Payload, ev.Subject!.ProcessId)).Select(t => t.ProcessId).Distinct().Count());

        e.Current = [];
        var exits = 0;
        for (var n = 0; n < 5; n++)
        {
            exits += c.Poll(x);
        }

        Assert.Equal(7, exits);
    }

    [Fact]
    public void First_poll_is_a_silent_baseline()
    {
        var (c, e, x, i) = Setup();
        e.Current = [P(1, 0), P(2, 0)];
        Assert.Equal(0, c.Poll(x));
        Assert.Empty(i.Events);
    }

    [Fact]
    public void Start_and_exit_are_reported_with_identity_and_parent()
    {
        var (c, e, x, i) = Setup();
        e.Current = [P(10, -100)];
        c.Poll(x);
        e.Current = [P(10, -100), P(20, -1, 10, "C:\\app.exe")];
        c.Poll(x);
        e.Current = [P(10, -100)];
        c.Poll(x);

        var started = i.Events.Select(v => v.Payload).OfType<ProcessStartedPayload>().Single();
        Assert.Equal("C:\\app.exe", started.ImagePath);
        Assert.Equal(10, started.Parent?.ProcessId);
        Assert.Contains(i.Events, v => v.Payload is ProcessExitedPayload && v.Subject?.ProcessId == 20);
        Assert.All(i.Events, v => Assert.Equal(TelemetrySource.ProcessSnapshot, v.Provenance.Source));
    }

    [Fact]
    public void Reused_pid_is_a_new_process_not_the_old_one()
    {
        var (c, e, x, i) = Setup();
        e.Current = [P(30, -50)];
        c.Poll(x);
        e.Current = [P(30, -5)];
        c.Poll(x);

        Assert.Equal(1, i.Events.Count(v => v.Payload is ProcessStartedPayload));
        Assert.Equal(1, i.Events.Count(v => v.Payload is ProcessExitedPayload));
        Assert.NotEqual(i.Events[0].DedupKey, i.Events[1].DedupKey);
    }

    [Fact]
    public void Parent_that_started_after_the_child_is_not_accepted()
    {
        var (c, e, x, i) = Setup();
        e.Current = [];
        c.Poll(x);
        e.Current = [P(5, -1, ppid: 6), P(6, 0)];
        c.Poll(x);

        var child = i.Events.Where(v => v.Subject?.ProcessId == 5).Select(v => v.Payload).OfType<ProcessStartedPayload>().Single();
        Assert.Null(child.Parent);
        Assert.Equal(6, child.ParentProcessId);
    }

    [Fact]
    public void Image_path_can_be_excluded_for_minimisation()
    {
        var (c, e, x, i) = Setup(new ProcessSnapshotOptions { IncludeImagePath = false });
        c.Poll(x);
        e.Current = [P(7, -1, null, "C:\\Users\\someone\\x.exe")];
        c.Poll(x);
        Assert.Null(Assert.IsType<ProcessStartedPayload>(Assert.Single(i.Events).Payload).ImagePath);
    }

    [Fact]
    public void A_mass_change_is_capped_per_poll()
    {
        var (c, e, x, i) = Setup(new ProcessSnapshotOptions { MaxEventsPerPoll = 10 });
        c.Poll(x);
        e.Current = [.. Enumerable.Range(1, 500).Select(n => P(n, -1))];
        Assert.Equal(10, c.Poll(x));
        Assert.Equal(10, i.Events.Count);
    }

    [Fact]
    public void Emitted_events_pass_validation()
    {
        var (c, e, x, i) = Setup();
        c.Poll(x);
        e.Current = [P(7, -1, 1, "C:\\x.exe")];
        c.Poll(x);
        var evt = Assert.Single(i.Events);
        Assert.True(TelemetryEventValidator.Validate(evt, Make.Base, null).IsValid);
    }

    [Fact]
    public void Portable_enumerator_sees_the_current_process()
    {
        var snapshot = new PortableProcessEnumerator().Capture();
        Assert.Contains(snapshot.Processes, p => p.ProcessId == Environment.ProcessId);
    }
}

public sealed class EventLogTests
{
    private static string Xml(string provider, int id, long record, string channel, params (string Name, string Value)[] data)
    {
        var sb = new StringBuilder();
        sb.Append("<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System>");
        sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"<Provider Name='{provider}'/><EventID>{id}</EventID>");
        sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"<TimeCreated SystemTime='2026-01-01T00:00:05.0000000Z'/><EventRecordID>{record}</EventRecordID><Channel>{channel}</Channel>");
        sb.Append("</System><EventData>");
        foreach (var (n, v) in data)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"<Data Name='{n}'>{System.Security.SecurityElement.Escape(v)}</Data>");
        }

        sb.Append("</EventData></Event>");
        return sb.ToString();
    }

    private static EventLogMapResult MapXml(string xml)
    {
        Assert.True(EventLogXmlParser.TryParse(xml, out var rec, out var err), err);
        return EventLogMapper.Map(rec!);
    }

    [Fact]
    public void Service_install_7045_is_mapped_by_field_name()
    {
        var r = MapXml(Xml("Service Control Manager", 7045, 100, "System",
            ("ImagePath", "C:\\evil.exe"), ("ServiceName", "Evil"), ("StartType", "auto start"), ("ServiceType", "user mode service"), ("AccountName", "LocalSystem")));
        var p = Assert.IsType<ServiceInstalledPayload>(r.Draft!.Payload);
        Assert.Equal("Evil", p.ServiceName);
        Assert.Equal("C:\\evil.exe", p.ImagePath);
        Assert.Equal("eventlog:SYSTEM:100", r.Draft.DedupKey);
        Assert.Equal(TimeBasis.Source, r.Draft.TimeBasis);
        Assert.Equal(100, r.Draft.SourceRecordId);
        Assert.Equal(Make.Base.AddSeconds(5), r.Draft.SourceTimeUtc);
    }

    [Fact]
    public void Task_content_is_reduced_to_hash_and_length_only()
    {
        const string content = "<Task><Actions><Exec><Command>cmd</Command><Arguments>--password hunter2</Arguments></Exec></Actions></Task>";
        var r = MapXml(Xml("Microsoft-Windows-Security-Auditing", 4698, 7, "Security",
            ("SubjectUserSid", "S-1-5-21-1"), ("SubjectUserName", "alice"), ("TaskName", "\\Backup"), ("TaskContent", content)));
        var p = Assert.IsType<ScheduledTaskChangedPayload>(r.Draft!.Payload);
        Assert.Equal(ScheduledTaskChange.Created, p.Change);
        Assert.Equal(content.Length, p.DefinitionLength);
        Assert.Equal(64, p.DefinitionSha256!.Length);
        Assert.Equal("S-1-5-21-1", p.ActorSid);
        var serialised = System.Text.Json.JsonSerializer.Serialize(r.Draft.Payload);
        Assert.DoesNotContain("hunter2", serialised, StringComparison.Ordinal);
        Assert.DoesNotContain("alice", serialised, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4699, ScheduledTaskChange.Deleted)]
    [InlineData(4702, ScheduledTaskChange.Updated)]
    public void Task_delete_and_update_are_mapped(int id, ScheduledTaskChange expected)
    {
        var r = MapXml(Xml("Microsoft-Windows-Security-Auditing", id, 8, "Security", ("TaskName", "\\T")));
        Assert.Equal(expected, Assert.IsType<ScheduledTaskChangedPayload>(r.Draft!.Payload).Change);
    }

    [Fact]
    public void Logons_keep_only_sid_and_type()
    {
        var ok = MapXml(Xml("Microsoft-Windows-Security-Auditing", 4624, 9, "Security",
            ("LogonType", "10"), ("TargetUserSid", "S-1-5-21-5"), ("TargetUserName", "bob"), ("IpAddress", "10.1.2.3"), ("WorkstationName", "PC")));
        var p = Assert.IsType<LogonPayload>(ok.Draft!.Payload);
        Assert.Equal(LogonOutcome.Succeeded, p.Outcome);
        Assert.Equal(10, p.LogonType);
        var json = System.Text.Json.JsonSerializer.Serialize(p);
        Assert.DoesNotContain("bob", json, StringComparison.Ordinal);
        Assert.DoesNotContain("10.1.2.3", json, StringComparison.Ordinal);

        var failed = MapXml(Xml("Microsoft-Windows-Security-Auditing", 4625, 10, "Security", ("LogonType", "3"), ("TargetUserSid", "S-1-0-0")));
        Assert.Equal(LogonOutcome.Failed, Assert.IsType<LogonPayload>(failed.Draft!.Payload).Outcome);
    }

    [Fact]
    public void Field_order_does_not_matter()
    {
        var a = MapXml(Xml("Service Control Manager", 7045, 1, "System", ("ServiceName", "A"), ("ImagePath", "x")));
        var b = MapXml(Xml("Service Control Manager", 7045, 1, "System", ("ImagePath", "x"), ("ServiceName", "A")));
        Assert.Equal(a.Draft!.Payload, b.Draft!.Payload);
    }

    [Fact]
    public void Recognised_event_missing_required_fields_is_rejected_not_guessed()
    {
        Assert.NotNull(MapXml(Xml("Service Control Manager", 7045, 1, "System", ("ImagePath", "x"))).RejectReason);
        Assert.NotNull(MapXml(Xml("Microsoft-Windows-Security-Auditing", 4698, 1, "Security", ("SubjectUserSid", "S"))).RejectReason);
        Assert.NotNull(MapXml(Xml("Microsoft-Windows-Security-Auditing", 4624, 1, "Security", ("LogonType", "abc"))).RejectReason);
    }

    [Fact]
    public void Wrong_provider_or_channel_is_not_mapped_so_lookalikes_are_ignored()
    {
        Assert.False(MapXml(Xml("Evil Provider", 7045, 1, "System", ("ServiceName", "A"))).Recognised);
        Assert.False(MapXml(Xml("Service Control Manager", 7045, 1, "Application", ("ServiceName", "A"))).Recognised);
        Assert.False(MapXml(Xml("Service Control Manager", 7036, 1, "System", ("ServiceName", "A"))).Recognised);
    }

    [Fact]
    public void Dtd_and_entity_expansion_are_refused()
    {
        const string bomb = "<?xml version='1.0'?><!DOCTYPE lolz [<!ENTITY a 'aaaaaaaaaa'><!ENTITY b '&a;&a;&a;&a;&a;&a;'>]><Event><System/></Event>";
        Assert.False(EventLogXmlParser.TryParse(bomb, out _, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void Oversized_and_malformed_documents_are_refused()
    {
        Assert.False(EventLogXmlParser.TryParse(new string('x', EventLogXmlParser.MaxDocumentCharacters + 1), out _, out _));
        Assert.False(EventLogXmlParser.TryParse("<Event><System>", out _, out _));
        Assert.False(EventLogXmlParser.TryParse(string.Empty, out _, out _));
        Assert.False(EventLogXmlParser.TryParse("<Event><System/></Event>", out _, out var missing));
        Assert.Contains("missing", missing, StringComparison.Ordinal);
    }

    [Fact]
    public void Too_many_data_fields_are_refused()
    {
        var fields = Enumerable.Range(0, 100).Select(n => ($"F{n}", "v")).ToArray();
        Assert.False(EventLogXmlParser.TryParse(Xml("Service Control Manager", 7045, 1, "System", fields), out _, out var err));
        Assert.Contains("too many", err, StringComparison.Ordinal);
    }

    [Fact]
    public void Mapped_drafts_pass_validation_end_to_end()
    {
        var r = MapXml(Xml("Service Control Manager", 7045, 1, "System", ("ServiceName", "A")));
        var ctx = new CollectorContext(new CollectorDescriptor("eventlog", "1", TelemetrySource.WindowsEventLog, "evt"), Guid.NewGuid(), new Sink(), new ManualTimeProvider(), new InMemoryCheckpointStore());
        Assert.Equal(EmitOutcome.Accepted, ctx.Emit(r.Draft!));
    }

    private sealed class Sink : ITelemetryIngress
    {
        public double Pressure => 0;

        public bool TryEnqueue(TelemetryEvent telemetryEvent, TelemetryPriority priority)
            => TelemetryEventValidator.Validate(telemetryEvent, Make.Base.AddMinutes(1), null).IsValid;
    }
}
