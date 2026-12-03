using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Mpai.Mmm.Server;

// DIRECT HTTPS (2026-12-03): the world reached at this PC's own address, with no tunnel. The certificate is made here and signed by itself: no name, no DNS record and nothing to
// obtain, and each browser warns the first time (the person goes on past the warning; the connection is encrypted, who is at the other end is not vouched for). For tests and
// invited people; a certificate of a name takes its place when the world has one. The certificate is kept, so that a browser that accepted it does not ask again.
public sealed record DirectHttps(int Port, X509Certificate2 Certificate)
{
    public static DirectHttps Create(int port, IEnumerable<string> addresses, string file)
    {
        var wanted = addresses.Where(a => a.Length > 0).Distinct().ToList();
        if (File.Exists(file))
        {
            var kept = X509CertificateLoader.LoadPkcs12FromFile(file, null);
            if (kept.NotAfter > DateTime.Now.AddDays(7) && wanted.All(a => kept.MatchesHostname(a))) return new DirectHttps(port, kept);
        }
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=MMM world", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        foreach (var a in wanted)
            if (IPAddress.TryParse(a, out var ip)) names.AddIpAddress(ip); else names.AddDnsName(a);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var made = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(180));
        var bytes = made.Export(X509ContentType.Pkcs12);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        File.WriteAllBytes(file, bytes);
        return new DirectHttps(port, X509CertificateLoader.LoadPkcs12(bytes, null));
    }
}
