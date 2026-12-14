namespace Markwardt.AutoSystem.Remote;

/// <summary>The certificate phones connect with, made on this computer the first time.</summary>
internal interface ICertificateStore
{
    /// <summary>Gets the certificate, making it when there is none.</summary>
    /// <returns>The certificate with its key.</returns>
    X509Certificate2 Get();

    /// <summary>Gets the SHA-256 fingerprint a browser shows, so the user can compare it.</summary>
    /// <returns>Pairs of hexadecimal digits with colons between.</returns>
    string Fingerprint();
}

/// <inheritdoc />
/// <param name="file">Where the certificate and its key are kept.</param>
internal sealed class CertificateStore(string file) : ICertificateStore
{
    /// <inheritdoc />
    public X509Certificate2 Get()
    {
        if (!File.Exists(file))
        {
            using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            CertificateRequest request = new($"CN={Environment.MachineName}", key, HashAlgorithmName.SHA256);
            SubjectAlternativeNameBuilder names = new();
            names.AddDnsName(Environment.MachineName);
            names.AddDnsName(Environment.MachineName + ".local");
            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
            using X509Certificate2 made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string partial = file + $".{Environment.ProcessId}.part";
            using (FileStream stream = new(partial, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite }))
            {
                stream.Write(made.Export(X509ContentType.Pfx));
            }

            File.Move(partial, file, true);
        }

        return X509CertificateLoader.LoadPkcs12FromFile(file, null);
    }

    /// <inheritdoc />
    public string Fingerprint()
    {
        using X509Certificate2 certificate = Get();
        return string.Join(':', SHA256.HashData(certificate.RawData).Select(value => value.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)));
    }
}
