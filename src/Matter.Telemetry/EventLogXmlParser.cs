using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace Matter.Telemetry;

/// <summary>
/// Parses the XML of an event record. The XML is untrusted: DTDs and external resolution are disabled, and document
/// size, field count and value length are bounded. Anything outside the bounds makes the whole record invalid.
/// </summary>
public static class EventLogXmlParser
{
    public const int MaxDocumentCharacters = 512 * 1024;
    public const int MaxFields = 64;
    public const int MaxValueLength = 256 * 1024;

    public static bool TryParse(string xml, out EventLogRecordData? record, out string? error)
    {
        record = null;
        error = null;
        if (string.IsNullOrEmpty(xml) || xml.Length > MaxDocumentCharacters)
        {
            error = "document is empty or too large";
            return false;
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxDocumentCharacters,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };

        string? channel = null;
        string? provider = null;
        int? eventId = null;
        long? recordId = null;
        DateTimeOffset? time = null;
        var data = new Dictionary<string, string>(StringComparer.Ordinal);

        try
        {
            using var sr = new StringReader(xml);
            using var reader = XmlReader.Create(sr, settings);
            var more = reader.Read();
            while (more)
            {
                // ReadElementContentAsString moves the reader past the element, so those branches must not Read() again.
                var consumed = false;
                if (reader.NodeType != XmlNodeType.Element)
                {
                    more = reader.Read();
                    continue;
                }

                switch (reader.LocalName)
                {
                    case "Provider":
                        provider ??= reader.GetAttribute("Name");
                        break;
                    case "EventID":
                        var idText = reader.ReadElementContentAsString();
                        consumed = true;
                        eventId ??= int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
                        break;
                    case "EventRecordID":
                        var ridText = reader.ReadElementContentAsString();
                        consumed = true;
                        recordId ??= long.TryParse(ridText, NumberStyles.None, CultureInfo.InvariantCulture, out var rid) ? rid : null;
                        break;
                    case "TimeCreated":
                        time ??= DateTimeOffset.TryParse(reader.GetAttribute("SystemTime"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t) ? t : null;
                        break;
                    case "Channel":
                        var channelText = reader.ReadElementContentAsString();
                        consumed = true;
                        channel ??= channelText;
                        break;
                    case "Data":
                        var name = reader.GetAttribute("Name");
                        var wasEmpty = reader.IsEmptyElement;
                        var value = wasEmpty ? string.Empty : reader.ReadElementContentAsString();
                        consumed = !wasEmpty;
                        if (name is not null)
                        {
                            if (data.Count >= MaxFields)
                            {
                                error = "too many data fields";
                                return false;
                            }

                            if (value.Length > MaxValueLength)
                            {
                                error = "data value too long";
                                return false;
                            }

                            data[name] = value;
                        }

                        break;
                }

                more = consumed ? !reader.EOF : reader.Read();
            }
        }
        catch (XmlException ex)
        {
            error = $"malformed xml at line {ex.LineNumber}";
            return false;
        }

        if (channel is null || provider is null || eventId is null || recordId is null || time is null)
        {
            error = "required system fields are missing";
            return false;
        }

        record = new EventLogRecordData
        {
            Channel = channel,
            Provider = provider,
            EventId = eventId.Value,
            RecordId = recordId.Value,
            TimeCreatedUtc = time.Value,
            Data = data,
        };
        return true;
    }
}
