namespace FacebookHashkeyTools;

public static class HashKeyCalculator
{
    public static PackageHashKeyResult FromPackage(string filePath)
    {
        return AndroidOfficialPackageReader.Read(filePath);
    }

    public static PackageHashKeyResult FromPackage(string filePath, AndroidOfficialTools tools)
    {
        return AndroidOfficialPackageReader.Read(filePath, tools);
    }

    public static CertificateHashKeyResult FromCertificateBytes(byte[] certificateBytes)
    {
        return FacebookHashKeyConverter.FromCertificateBytes(certificateBytes);
    }
}
