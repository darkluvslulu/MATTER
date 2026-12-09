using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using Matter.Contracts;

namespace Matter.ProcessIntelligence.Windows;

/// <summary>
/// Reads the signing certificate embedded in a file's Authenticode signature, if there is one. It does NOT verify
/// the signature, the certificate chain or revocation, and it cannot see catalog signatures (which is how most
/// Windows system files are signed). The result is therefore a claim made by the file, labelled as unverified.
/// Verification with WinVerifyTrust is deliberately deferred; see docs/PROCESS_INTELLIGENCE.md.
/// </summary>
public sealed class EmbeddedSignatureReader : ISignatureReader
{
    public SignatureInfo Read(string imagePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imagePath);
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows())
        {
            return new SignatureInfo { State = MetadataState.Unsupported };
        }

        try
        {
            // SYSLIB0057 steers certificate loading to X509CertificateLoader, but that loads certificate files and cannot
            // read the Authenticode block of a signed PE file. CreateFromSignedFile has no non-obsolete equivalent, and
            // it does not execute or load the file. Suppression is limited to this single call.
#pragma warning disable SYSLIB0057
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(imagePath));
#pragma warning restore SYSLIB0057
            var subject = cert.Subject;
            return new SignatureInfo
            {
                State = MetadataState.Available,
                Kind = SignatureKind.EmbeddedUnverified,
                PublisherSubject = subject.Length <= TelemetryEventValidator.MaxPublisherLength ? subject : null,
                CertificateThumbprint = cert.Thumbprint.ToUpperInvariant(),
            };
        }
        catch (CryptographicException)
        {
            // Raised when the file has no embedded signature (or the signature block is unreadable).
            return new SignatureInfo { State = MetadataState.Available, Kind = SignatureKind.NoEmbeddedSignature };
        }
        catch (System.IO.IOException)
        {
            return new SignatureInfo { State = MetadataState.Failed };
        }
        catch (UnauthorizedAccessException)
        {
            return new SignatureInfo { State = MetadataState.AccessDenied };
        }
    }
}
