# FacebookHashkeyTools

获取 Android Release APK 的 Facebook Hash Key、Package Name、Class Name 的工具，包含支持拖拽的 Windows 图形界面和命令行版本。

Facebook 登录控制台需要的 Android Key Hash 是：

```text
Base64(SHA1(Android signing certificate DER))
```

本工具以准确性为优先，使用 Unity 自带的 Android 工具链：

- `keytool -printcert -jarfile <apk> -v` 获取 Release APK 签名证书 SHA1
- 将 SHA1 转为 Facebook 需要的 Base64 Hash Key
- `aapt dump badging <apk>` 获取 Package Name 和入口 Class Name

默认会扫描 `D:\Unity` 下已安装的 Unity，选择版本最高且带 Android Build Support 的 Unity。界面里也可以切换不同 Unity 版本。

## 三种方案

### 1. 代码方式获取

图形界面的 `1 代码方式` Tab 提供 Java 示例和步骤。这个方案适合在真机安装后复核实际运行包的签名。

### 2. Release APK 获取

图形界面的 `2 Release APK` Tab 支持拖拽最终签名后的 `.apk`。这是交付前最推荐的验证方式，因为它直接读取最终产物。

### 3. 签名文件获取

图形界面的 `3 签名文件` Tab 支持：

- 手动选择 `.jks` / `.keystore`
- 扫描 Android/Unity 工程目录自动发现签名文件
- 解析 `build.gradle` / `build.gradle.kts` 里的 `signingConfigs`
- 自动填充 `storeFile`、`storePassword`、`keyAlias`、`keyPassword`
- 兼容 `storeFile file('../xxx.jks')`、绝对路径、`rootProject.file(...)`、`$rootDir`、`$projectDir`、Gradle 属性和环境变量
- 拖入 Android 项目目录时，会尽量从 Gradle / AndroidManifest.xml 解析 `Package Name` 和入口 `Class Name`
- 如果签名密码变量没有在 `gradle.properties` 或环境变量中命中，会在项目文本文件中按变量名后备搜索
- 密码输入框支持切换明文显示
- 输入密码和可选 Alias
- 输出签名文件内证书对应的 Facebook Hash Key

该方案等价于文档中的：

```bash
keytool -exportcert -alias xxx -keystore xxx.jks | openssl sha1 -binary | openssl base64
```

程序内部使用 `keytool -list -v -keystore ...` 读取 SHA1，再由程序转换成 Base64，因此不依赖 openssl。

准确性优先级建议：

1. 最终 Release APK：最适合确认投放/分发用的实际签名。
2. 签名文件：适合在出包前提前计算。
3. 代码方式：适合真机安装后复核。

## 图形界面使用

打开 Release 包里的：

```text
fbhashkey-gui.exe
```

选择 Unity 版本后，把 `.apk` 文件拖入窗口即可。界面会显示：

- Facebook Hash Key
- Package Name
- Class Name：Facebook 推广常用的入口 Activity 类名
- SHA1 指纹
- 签名来源
- 证书 Subject

下方有可滚动的错误日志区域；文件格式不支持、未签名、解析失败等错误都会显示在这里。

## 命令行使用

```powershell
fbhashkey.exe .\app-release.apk
```

只输出可复制到 Facebook 控制台的 Hash Key：

```powershell
fbhashkey.exe --cert-only .\app-release.apk
```

输出 JSON：

```powershell
fbhashkey.exe --json .\app-release.apk
```

普通输出也会包含 Package Name 和 Class Name。Class Name 来自所选 Unity 的 `aapt dump badging` 输出。

为保证稳定准确，本工具只处理最终签名后的 Release APK。AAB 不是最终安装包，不直接用于 Facebook 推广信息计算。

## Release 打包

在仓库根目录执行：

```powershell
.\scripts\publish-release.ps1
```

脚本会生成 Windows x64 Release 包：

```text
artifacts\release\fbhashkey-win-x64.zip
```

包内包含：

- `fbhashkey-gui.exe`：支持拖拽的图形界面
- `fbhashkey.exe`：命令行工具

## 工具依赖

- Unity 安装目录默认：`D:\Unity`
- Unity 需要安装 Android Build Support
- 使用 Unity 自带 `OpenJDK\bin\keytool.exe`
- 使用 Unity 自带 `SDK\build-tools\<version>\aapt.exe`
