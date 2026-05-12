using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FacebookHashkeyTools;

var tests = new (string Name, Action Test)[]
{
    ("calculates Facebook hash from certificate DER bytes", CalculatesFacebookHashFromCertificate),
    ("parses keytool certificate SHA1 output", ParsesKeyToolCertificateSha1Output),
    ("parses keytool keystore output", ParsesKeyToolKeystoreOutput),
    ("parses aapt package and class output", ParsesAaptPackageAndClassOutput),
    ("reads Android project app info", ReadsAndroidProjectAppInfo),
    ("parses Gradle signing config relative storeFile", ParsesGradleSigningConfigRelativeStoreFile),
    ("parses Gradle signing config absolute storeFile", ParsesGradleSigningConfigAbsoluteStoreFile),
    ("parses Windows absolute storeFile property", ParsesWindowsAbsoluteStoreFileProperty),
    ("parses Gradle rootProject file storeFile", ParsesGradleRootProjectFileStoreFile),
    ("parses Kotlin Gradle signing config", ParsesKotlinGradleSigningConfig),
    ("parses Gradle signing config properties", ParsesGradleSigningConfigProperties),
    ("parses Gradle property functions", ParsesGradlePropertyFunctions),
    ("falls back to project files for Gradle signing passwords", FallsBackToProjectFilesForGradleSigningPasswords),
    ("returns non-zero for missing CLI input", CliReturnsNonZeroForMissingInput)
};

var failures = 0;
foreach (var (name, test) in tests)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL {name}");
        Console.WriteLine(ex);
    }
}

return failures == 0 ? 0 : 1;

static void CalculatesFacebookHashFromCertificate()
{
    var certificateBytes = TestCertificates.CreateCertificateBytes();
    using var sha1 = SHA1.Create();
    var expected = Convert.ToBase64String(sha1.ComputeHash(certificateBytes));

    var result = HashKeyCalculator.FromCertificateBytes(certificateBytes);

    AssertEqual(expected, result.FacebookHashKey);
    AssertEqual("CN=FacebookHashkeyTools Test", result.Subject);
}

static void ParsesKeyToolCertificateSha1Output()
{
    const string output = """
                          签名者 #1:

                          签名:

                          所有者: CN=Unknown, OU=Unknown, O=Unknown, L=Unknown, ST=Unknown, C=Unknown
                          发布者: CN=Unknown, OU=Unknown, O=Unknown, L=Unknown, ST=Unknown, C=Unknown
                          证书指纹:
                          	 SHA1: 7D:C4:A4:1D:50:68:5E:24:31:91:FD:D1:BD:3B:E3:6E:7E:14:7E:03
                          	 SHA256: E6:21:23:C8:EA:A8:95:D8:07:DC:22:2E:A8:84:74:A3:AF:41:90:4F:7E:C3:6D:09:D7:43:4C:3E:AA:69:38:CC
                          """;

    var certificates = AndroidOfficialToolOutputParser.ParseKeyToolCertificates(output);
    var expected = Convert.ToBase64String(Convert.FromHexString("7DC4A41D50685E243191FDD1BD3BE36E7E147E03"));

    AssertEqual(1, certificates.Count);
    AssertEqual(expected, certificates[0].FacebookHashKey);
    AssertEqual("7DC4A41D50685E243191FDD1BD3BE36E7E147E03", certificates[0].Sha1Fingerprint);
    AssertEqual("CN=Unknown, OU=Unknown, O=Unknown, L=Unknown, ST=Unknown, C=Unknown", certificates[0].Subject);
}

static void ParsesKeyToolKeystoreOutput()
{
    const string output = """
                          密钥库类型: PKCS12
                          密钥库提供方: SUN

                          您的密钥库包含 1 个条目

                          别名名称: release
                          创建日期: 2026-05-11
                          条目类型: PrivateKeyEntry
                          证书链长度: 1
                          证书[1]:
                          所有者: CN=Release, OU=Dev, O=Company
                          发布者: CN=Release, OU=Dev, O=Company
                          证书指纹:
                          	 SHA1: 01:23:45:67:89:AB:CD:EF:01:23:45:67:89:AB:CD:EF:01:23:45:67
                          """;

    var certificates = AndroidOfficialToolOutputParser.ParseKeystoreCertificates(output);
    var expected = Convert.ToBase64String(Convert.FromHexString("0123456789ABCDEF0123456789ABCDEF01234567"));

    AssertEqual(1, certificates.Count);
    AssertEqual("release", certificates[0].Alias);
    AssertEqual(expected, certificates[0].Certificate.FacebookHashKey);
    AssertEqual("CN=Release, OU=Dev, O=Company", certificates[0].Certificate.Subject);
}

static void ParsesAaptPackageAndClassOutput()
{
    const string output = """
                          package: name='com.hg.gearheroclash.android' versionCode='102' versionName='1.0.2'
                          launchable-activity: name='com.unity3d.player.UnityPlayerActivity'  label='' icon=''
                          """;

    var appInfo = AndroidOfficialToolOutputParser.ParseAaptBadging(output);

    AssertEqual("com.hg.gearheroclash.android", appInfo.PackageName);
    AssertEqual("com.unity3d.player.UnityPlayerActivity", appInfo.ClassName);
}

static void ReadsAndroidProjectAppInfo()
{
    using var fixture = AndroidProjectFixture.Create(
        """
        plugins {
            id 'com.android.application'
        }

        android {
            namespace 'com.hg.namespace'
            defaultConfig {
                applicationId 'com.hg.game'
            }
        }
        """,
        """
        <manifest xmlns:android="http://schemas.android.com/apk/res/android">
            <application>
                <activity android:name=".MainActivity" android:exported="true">
                    <intent-filter>
                        <action android:name="android.intent.action.MAIN" />
                        <category android:name="android.intent.category.LAUNCHER" />
                    </intent-filter>
                </activity>
            </application>
        </manifest>
        """);

    var appInfo = AndroidProjectInfoReader.ReadFromDirectory(fixture.Root);

    AssertEqual("com.hg.game", appInfo.PackageName);
    AssertEqual("com.hg.game.MainActivity", appInfo.ClassName);
}

static void ParsesGradleSigningConfigRelativeStoreFile()
{
    using var fixture = GradleFixture.Create("""
                                            android {
                                                signingConfigs {
                                                    release {
                                                        storeFile file('../sign/release.jks')
                                                        storePassword 'store-pass'
                                                        keyAlias 'release'
                                                        keyPassword 'key-pass'
                                                    }
                                                }
                                            }
                                            """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual("release", config.Name);
    AssertEqual(Path.GetFullPath(Path.Combine(fixture.Root, "sign", "release.jks")), config.StoreFilePath);
    AssertEqual("store-pass", config.StorePassword);
    AssertEqual("release", config.KeyAlias);
    AssertEqual("key-pass", config.KeyPassword);
}

static void ParsesGradleSigningConfigAbsoluteStoreFile()
{
    var absolutePath = Path.Combine(Path.GetTempPath(), "release-absolute.jks");
    using var fixture = GradleFixture.Create($$"""
                                             android {
                                                 signingConfigs {
                                                     release {
                                                         storeFile file('{{absolutePath.Replace("\\", "\\\\")}}')
                                                         storePassword "store-pass"
                                                         keyAlias "release"
                                                     }
                                                 }
                                             }
                                             """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual(Path.GetFullPath(absolutePath), config.StoreFilePath);
    AssertEqual("store-pass", config.StorePassword);
    AssertEqual("release", config.KeyAlias);
}

static void ParsesWindowsAbsoluteStoreFileProperty()
{
    using var fixture = GradleFixture.Create(
        """
        android {
            signingConfigs {
                release {
                    storeFile file(RELEASE_STORE_FILE)
                    storePassword 'store-pass'
                    keyAlias 'release'
                }
            }
        }
        """,
        """
        RELEASE_STORE_FILE=C:\keys\release.jks
        """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual(Path.GetFullPath(@"C:\keys\release.jks"), config.StoreFilePath);
}

static void ParsesGradleRootProjectFileStoreFile()
{
    using var fixture = GradleFixture.Create("""
                                            android {
                                                signingConfigs {
                                                    release {
                                                        storeFile rootProject.file('sign/root-release.jks')
                                                        storePassword 'store-pass'
                                                        keyAlias 'release'
                                                    }
                                                }
                                            }
                                            """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual(Path.GetFullPath(Path.Combine(fixture.Root, "sign", "root-release.jks")), config.StoreFilePath);
    AssertEqual("store-pass", config.StorePassword);
    AssertEqual("release", config.KeyAlias);
}

static void ParsesKotlinGradleSigningConfig()
{
    using var fixture = GradleFixture.Create(
        """
        android {
            signingConfigs {
                create("release") {
                    storeFile = file("$projectDir/sign/release.jks")
                    storePassword = "store-pass"
                    keyAlias = "release"
                    keyPassword = "key-pass"
                }
            }
        }
        """,
        gradleFileName: "build.gradle.kts");

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual("release", config.Name);
    AssertEqual(Path.GetFullPath(Path.Combine(fixture.Root, "app", "sign", "release.jks")), config.StoreFilePath);
    AssertEqual("store-pass", config.StorePassword);
    AssertEqual("release", config.KeyAlias);
    AssertEqual("key-pass", config.KeyPassword);
}

static void ParsesGradleSigningConfigProperties()
{
    using var fixture = GradleFixture.Create(
        """
        android {
            signingConfigs {
                debug {
                    storeFile file(RELEASE_STORE_FILE)
                    storePassword RELEASE_STORE_PASSWORD
                    keyAlias RELEASE_KEY_ALIAS
                    keyPassword RELEASE_KEY_PASSWORD
                }
            }
        }
        """,
        """
        RELEASE_STORE_FILE=../keys/debug.keystore
        RELEASE_STORE_PASSWORD=android
        RELEASE_KEY_ALIAS=androiddebugkey
        RELEASE_KEY_PASSWORD=android
        """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual(Path.GetFullPath(Path.Combine(fixture.Root, "keys", "debug.keystore")), config.StoreFilePath);
    AssertEqual("android", config.StorePassword);
    AssertEqual("androiddebugkey", config.KeyAlias);
    AssertEqual("android", config.KeyPassword);
}

static void ParsesGradlePropertyFunctions()
{
    using var fixture = GradleFixture.Create(
        """
        android {
            signingConfigs {
                release {
                    storeFile.set(file(project.property("RELEASE_STORE_FILE") as String))
                    storePassword = project.property("RELEASE_STORE_PASSWORD") as String
                    keyAlias = findProperty("RELEASE_KEY_ALIAS") as String
                    keyPassword = providers.gradleProperty("RELEASE_KEY_PASSWORD").get()
                }
            }
        }
        """,
        """
        RELEASE_STORE_FILE=../keys/release.keystore
        RELEASE_STORE_PASSWORD=store-pass
        RELEASE_KEY_ALIAS=release
        RELEASE_KEY_PASSWORD=key-pass
        """);

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual(Path.GetFullPath(Path.Combine(fixture.Root, "keys", "release.keystore")), config.StoreFilePath);
    AssertEqual("store-pass", config.StorePassword);
    AssertEqual("release", config.KeyAlias);
    AssertEqual("key-pass", config.KeyPassword);
}

static void FallsBackToProjectFilesForGradleSigningPasswords()
{
    using var fixture = GradleFixture.Create(
        """
        android {
            signingConfigs {
                release {
                    storeFile file('../keys/release.keystore')
                    storePassword RELEASE_STORE_PASSWORD
                    keyAlias RELEASE_KEY_ALIAS
                    keyPassword RELEASE_KEY_PASSWORD
                }
            }
        }
        """,
        extraFiles: new Dictionary<string, string>
        {
            ["signing.env"] = """
                            RELEASE_STORE_PASSWORD=fallback-store
                            RELEASE_KEY_ALIAS=fallback-alias
                            RELEASE_KEY_PASSWORD=fallback-key
                            """
        });

    var config = GradleSigningConfigReader.ReadFromDirectory(fixture.Root).Single();

    AssertEqual("fallback-store", config.StorePassword);
    AssertEqual("fallback-alias", config.KeyAlias);
    AssertEqual("fallback-key", config.KeyPassword);
}

static void CliReturnsNonZeroForMissingInput()
{
    using var output = new StringWriter();
    using var error = new StringWriter();

    var exitCode = Cli.RunAsync([], output, error).GetAwaiter().GetResult();

    AssertEqual(1, exitCode);
    AssertContains("Usage:", output.ToString());
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }
}

static void AssertContains(string expected, string actual)
{
    if (!actual.Contains(expected, StringComparison.Ordinal))
    {
        throw new InvalidOperationException($"Expected text to contain '{expected}', got '{actual}'.");
    }
}

internal static class TestCertificates
{
    public static byte[] CreateCertificateBytes()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=FacebookHashkeyTools Test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(30));

        return certificate.Export(X509ContentType.Cert);
    }
}

internal sealed class GradleFixture : IDisposable
{
    private GradleFixture(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public static GradleFixture Create(
        string buildGradle,
        string? properties = null,
        string gradleFileName = "build.gradle",
        IReadOnlyDictionary<string, string>? extraFiles = null)
    {
        var root = Path.Combine(Path.GetTempPath(), $"fbhashkey-gradle-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "app");
        Directory.CreateDirectory(app);
        File.WriteAllText(Path.Combine(app, gradleFileName), buildGradle);

        if (properties is not null)
        {
            File.WriteAllText(Path.Combine(root, "gradle.properties"), properties);
        }

        if (extraFiles is not null)
        {
            foreach (var (relativePath, content) in extraFiles)
            {
                var path = Path.Combine(root, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, content);
            }
        }

        return new GradleFixture(root);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}

internal sealed class AndroidProjectFixture : IDisposable
{
    private AndroidProjectFixture(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public static AndroidProjectFixture Create(string buildGradle, string manifest)
    {
        var root = Path.Combine(Path.GetTempPath(), $"fbhashkey-android-{Guid.NewGuid():N}");
        var app = Path.Combine(root, "app");
        var manifestDirectory = Path.Combine(app, "src", "main");
        Directory.CreateDirectory(manifestDirectory);
        File.WriteAllText(Path.Combine(root, "settings.gradle"), "pluginManagement { repositories { google(); mavenCentral(); gradlePluginPortal() } }");
        File.WriteAllText(Path.Combine(app, "build.gradle"), buildGradle);
        File.WriteAllText(Path.Combine(manifestDirectory, "AndroidManifest.xml"), manifest);
        return new AndroidProjectFixture(root);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
