using FacebookHashkeyTools;

namespace FacebookHashkeyTools.Gui;

public sealed class MainForm : Form
{
    private readonly ComboBox _unitySelector = new();
    private readonly Button _refreshUnityButton = new();
    private readonly TabControl _tabs = new();
    private readonly Panel _apkDropZone = new();
    private readonly Button _browseApkButton = new();
    private readonly TextBox _keystorePath = new();
    private readonly TextBox _keystorePassword = new();
    private readonly TextBox _keystoreAlias = new();
    private readonly TextBox _keystoreKeyPassword = new();
    private readonly TextBox _projectPackageName = new();
    private readonly TextBox _projectClassName = new();
    private readonly CheckBox _showPasswords = new();
    private readonly Button _browseKeystoreButton = new();
    private readonly Button _scanProjectButton = new();
    private readonly Button _readKeystoreButton = new();
    private readonly ListBox _keystoreCandidates = new();
    private readonly Button _copySelectedButton = new();
    private readonly Button _copyAllButton = new();
    private readonly Button _clearResultsButton = new();
    private readonly Button _clearLogButton = new();
    private readonly ListView _results = new();
    private readonly RichTextBox _log = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private AndroidAppInfo? _currentProjectAppInfo;

    public MainForm()
    {
        Text = "Facebook Hash Key Tool";
        MinimumSize = new Size(1040, 820);
        Size = new Size(1220, 860);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
        BackColor = Color.FromArgb(246, 248, 251);
        AllowDrop = true;

        BuildLayout();
        WireEvents();
        LoadUnityToolchains();
        AppendLog("Ready. Accuracy priority: final Release APK > keystore file > runtime code verification.");
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(18),
            BackColor = BackColor
        };

        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

        root.Controls.Add(BuildToolchainBar(), 0, 0);
        root.Controls.Add(BuildTabs(), 0, 1);
        root.Controls.Add(BuildTitledArea("结果", BuildResultsPanel()), 0, 2);
        root.Controls.Add(BuildTitledArea("错误日志", BuildLogPanel()), 0, 3);

        _statusStrip.Dock = DockStyle.Fill;
        _statusStrip.SizingGrip = false;
        _statusStrip.BackColor = BackColor;
        _statusStrip.Items.Add(_statusLabel);
        _statusLabel.Text = "Ready";
        root.Controls.Add(_statusStrip, 0, 4);

        Controls.Add(root);
    }

    private Control BuildToolchainBar()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 12)
        };

        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));

        var label = new Label
        {
            Text = "Unity版本",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(31, 41, 55),
            Font = new Font(Font.FontFamily, 10F, FontStyle.Bold)
        };

        _unitySelector.Dock = DockStyle.Fill;
        _unitySelector.DropDownStyle = ComboBoxStyle.DropDownList;

        ConfigureSecondaryButton(_refreshUnityButton, "刷新");
        _refreshUnityButton.Dock = DockStyle.Fill;

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(_unitySelector, 1, 0);
        panel.Controls.Add(_refreshUnityButton, 2, 0);
        return panel;
    }

    private Control BuildTabs()
    {
        _tabs.Dock = DockStyle.Fill;
        _tabs.Controls.Add(BuildCodeTutorialTab());
        _tabs.Controls.Add(BuildApkTab());
        _tabs.Controls.Add(BuildKeystoreTab());
        return _tabs;
    }

    private TabPage BuildCodeTutorialTab()
    {
        var page = new TabPage("1 代码方式");
        var text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            Font = new Font("Consolas", 9.5F, FontStyle.Regular, GraphicsUnit.Point),
            Text = """
                   代码方式用于在真机安装后的 App 内复核签名，适合确认“实际运行的包”是不是预期签名。

                   步骤：
                   1. 把下面方法临时放到 Android 工程 Activity 或 Unity Android 插件里。
                   2. 修改 packageName，或直接使用 context.getPackageName()。
                   3. 打 Release 包，并安装这个 Release 包，不要用 Debug 包。
                   4. 运行 App，在 Logcat 中过滤 KeyHash。
                   5. 得到的 Base64 字符串填入 Facebook 控制台。

                   Java 示例：

                   private void facebookHashKey(Context context) {
                       try {
                           PackageInfo info = context.getPackageManager().getPackageInfo(
                               context.getPackageName(),
                               PackageManager.GET_SIGNATURES);
                           for (Signature signature : info.signatures) {
                               MessageDigest md = MessageDigest.getInstance("SHA1");
                               md.update(signature.toByteArray());
                               Log.d("KeyHash", Base64.encodeToString(md.digest(), Base64.NO_WRAP));
                           }
                       } catch (Exception e) {
                           Log.e("KeyHash", "failed", e);
                       }
                   }

                   准确性建议：
                   - 最终 Release APK 方式最适合交付前验证。
                   - 代码方式最适合真机运行复核。
                   - Debug 包和 Release 包的结果不同。
                   - 如果渠道重新签名，必须用重新签名后的最终 APK 或真机运行结果。
                   """
        };

        page.Controls.Add(text);
        return page;
    }

    private TabPage BuildApkTab()
    {
        var page = new TabPage("2 Release APK");
        _apkDropZone.Dock = DockStyle.Fill;
        _apkDropZone.AllowDrop = true;
        _apkDropZone.BackColor = Color.White;
        _apkDropZone.Padding = new Padding(22);
        _apkDropZone.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(52, 111, 219), 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            var rect = _apkDropZone.ClientRectangle;
            rect.Width -= 1;
            rect.Height -= 1;
            e.Graphics.DrawRectangle(pen, rect);
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        var title = new Label
        {
            Text = "拖入最终签名后的 Release APK",
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 16F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 35, 52),
            TextAlign = ContentAlignment.BottomLeft
        };

        var subtitle = new Label
        {
            Text = "使用所选 Unity 的 keytool 读取签名 SHA1，使用 aapt 读取 Package Name / Class Name",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(91, 103, 122),
            TextAlign = ContentAlignment.TopLeft
        };

        _browseApkButton.Text = "选择 APK";
        _browseApkButton.Dock = DockStyle.Fill;
        _browseApkButton.Margin = new Padding(10, 30, 0, 30);
        _browseApkButton.FlatStyle = FlatStyle.Flat;
        _browseApkButton.BackColor = Color.FromArgb(52, 111, 219);
        _browseApkButton.ForeColor = Color.White;
        _browseApkButton.FlatAppearance.BorderSize = 0;

        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(subtitle, 0, 1);
        layout.Controls.Add(_browseApkButton, 1, 0);
        layout.SetRowSpan(_browseApkButton, 2);
        _apkDropZone.Controls.Add(layout);
        page.Controls.Add(_apkDropZone);
        return page;
    }

    private TabPage BuildKeystoreTab()
    {
        var page = new TabPage("3 签名文件");
        page.AllowDrop = true;
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(10),
            BackColor = Color.White,
            AllowDrop = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 9,
            AllowDrop = true
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        form.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        form.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _keystorePath.Dock = DockStyle.Fill;
        _keystorePassword.Dock = DockStyle.Fill;
        _keystorePassword.UseSystemPasswordChar = true;
        _keystoreAlias.Dock = DockStyle.Fill;
        _keystoreKeyPassword.Dock = DockStyle.Fill;
        _keystoreKeyPassword.UseSystemPasswordChar = true;
        _projectPackageName.Dock = DockStyle.Fill;
        _projectClassName.Dock = DockStyle.Fill;

        _showPasswords.Text = "显示密码";
        _showPasswords.Dock = DockStyle.Fill;
        _showPasswords.ForeColor = Color.FromArgb(31, 41, 55);

        ConfigureSecondaryButton(_browseKeystoreButton, "选择签名文件");
        ConfigureSecondaryButton(_scanProjectButton, "扫描目录");
        ConfigurePrimaryButton(_readKeystoreButton, "读取签名");

        form.Controls.Add(MakeLabel("签名文件"), 0, 0);
        form.Controls.Add(_keystorePath, 1, 0);
        form.Controls.Add(_browseKeystoreButton, 2, 0);
        form.Controls.Add(MakeLabel("密码"), 0, 1);
        form.Controls.Add(_keystorePassword, 1, 1);
        form.SetColumnSpan(_keystorePassword, 2);
        form.Controls.Add(MakeLabel("Alias"), 0, 2);
        form.Controls.Add(_keystoreAlias, 1, 2);
        form.SetColumnSpan(_keystoreAlias, 2);
        form.Controls.Add(MakeLabel("Key密码"), 0, 3);
        form.Controls.Add(_keystoreKeyPassword, 1, 3);
        form.Controls.Add(_showPasswords, 2, 3);
        form.Controls.Add(MakeLabel("Package"), 0, 4);
        form.Controls.Add(_projectPackageName, 1, 4);
        form.SetColumnSpan(_projectPackageName, 2);
        form.Controls.Add(MakeLabel("ClassName"), 0, 5);
        form.Controls.Add(_projectClassName, 1, 5);
        form.SetColumnSpan(_projectClassName, 2);
        form.Controls.Add(_scanProjectButton, 1, 6);
        form.Controls.Add(_readKeystoreButton, 2, 6);

        var dropHint = new Label
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(248, 250, 252),
            ForeColor = Color.FromArgb(52, 111, 219),
            TextAlign = ContentAlignment.MiddleCenter,
            Text = "拖入文件夹 / build.gradle / build.gradle.kts / .jks / .keystore"
        };
        dropHint.AllowDrop = true;
        form.Controls.Add(dropHint, 1, 7);
        form.SetColumnSpan(dropHint, 2);

        var hint = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(91, 103, 122),
            TextAlign = ContentAlignment.TopLeft,
            Text = "扫描目录会优先解析 build.gradle / build.gradle.kts 的 signingConfigs，支持绝对/相对 storeFile、$rootDir/$projectDir、Gradle 属性和环境变量。Alias 可留空，工具会输出 keystore 内所有证书。"
        };
        form.Controls.Add(hint, 1, 8);
        form.SetColumnSpan(hint, 2);

        _keystoreCandidates.Dock = DockStyle.Fill;
        _keystoreCandidates.HorizontalScrollbar = true;
        _keystoreCandidates.AllowDrop = true;

        root.Controls.Add(form, 0, 0);
        root.Controls.Add(BuildTitledArea("扫描到的签名文件", _keystoreCandidates), 1, 0);
        page.Controls.Add(root);
        RegisterKeystoreDropTargets(page);
        return page;
    }

    private void BuildResultsArea()
    {
        _results.Dock = DockStyle.Fill;
        _results.View = View.Details;
        _results.FullRowSelect = true;
        _results.GridLines = true;
        _results.HideSelection = false;
        _results.MultiSelect = true;
        _results.Columns.Add("来源", 190);
        _results.Columns.Add("Facebook Hash Key", 260);
        _results.Columns.Add("Package Name", 220);
        _results.Columns.Add("Class Name", 280);
        _results.Columns.Add("Alias", 160);
        _results.Columns.Add("SHA1", 340);
        _results.Columns.Add("方式", 190);
        _results.Columns.Add("证书 Subject", 320);
    }

    private Control BuildResultsPanel()
    {
        BuildResultsArea();

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0)
        };

        ConfigureSecondaryButton(_copySelectedButton, "复制选中信息");
        ConfigureSecondaryButton(_copyAllButton, "复制全部信息");
        ConfigureSecondaryButton(_clearResultsButton, "清空结果");

        buttons.Controls.Add(_clearResultsButton);
        buttons.Controls.Add(_copyAllButton);
        buttons.Controls.Add(_copySelectedButton);

        panel.Controls.Add(_results, 0, 0);
        panel.Controls.Add(buttons, 0, 1);
        return panel;
    }

    private Control BuildLogPanel()
    {
        _log.Dock = DockStyle.Fill;
        _log.ReadOnly = true;
        _log.BorderStyle = BorderStyle.FixedSingle;
        _log.BackColor = Color.FromArgb(16, 24, 39);
        _log.ForeColor = Color.FromArgb(229, 231, 235);
        _log.Font = new Font("Consolas", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
        _log.ScrollBars = RichTextBoxScrollBars.ForcedVertical;
        _log.WordWrap = false;

        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 0, 0)
        };

        ConfigureSecondaryButton(_clearLogButton, "清空日志");
        buttons.Controls.Add(_clearLogButton);

        panel.Controls.Add(_log, 0, 0);
        panel.Controls.Add(buttons, 0, 1);
        return panel;
    }

    private Control BuildTitledArea(string title, Control content)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 14),
            BackColor = BackColor
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var label = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = new Font(Font.FontFamily, 10F, FontStyle.Bold),
            ForeColor = Color.FromArgb(24, 35, 52),
            TextAlign = ContentAlignment.MiddleLeft
        };

        panel.Controls.Add(label, 0, 0);
        panel.Controls.Add(content, 0, 1);
        return panel;
    }

    private void WireEvents()
    {
        DragEnter += HandleDragEnter;
        DragDrop += HandleMainDragDropAsync;
        _apkDropZone.DragEnter += HandleDragEnter;
        _apkDropZone.DragDrop += HandleDragDropAsync;
        _refreshUnityButton.Click += (_, _) => LoadUnityToolchains();
        _browseApkButton.Click += HandleBrowseApkClickAsync;
        _browseKeystoreButton.Click += (_, _) => BrowseKeystore();
        _scanProjectButton.Click += (_, _) => ScanProjectForKeystores();
        _readKeystoreButton.Click += HandleReadKeystoreClickAsync;
        _showPasswords.CheckedChanged += (_, _) => TogglePasswordVisibility();
        _keystoreCandidates.DoubleClick += (_, _) =>
        {
            if (_keystoreCandidates.SelectedItem is string path)
            {
                _keystorePath.Text = path;
            }
            else if (_keystoreCandidates.SelectedItem is GradleSigningConfig config)
            {
                ApplyGradleSigningConfig(config);
            }
        };
        _keystoreCandidates.SelectedIndexChanged += (_, _) =>
        {
            if (_keystoreCandidates.SelectedItem is GradleSigningConfig config)
            {
                ApplyGradleSigningConfig(config);
            }
        };
        _copySelectedButton.Click += (_, _) => CopySelectedResults();
        _copyAllButton.Click += (_, _) => CopyAllResults();
        _clearResultsButton.Click += (_, _) =>
        {
            _results.Items.Clear();
            SetStatus("Results cleared");
        };
        _clearLogButton.Click += (_, _) =>
        {
            _log.Clear();
            SetStatus("Log cleared");
        };
    }

    private static void HandleDragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void HandleMainDragDropAsync(object? sender, DragEventArgs e)
    {
        if (_tabs.SelectedIndex == 2)
        {
            HandleKeystoreDrop(sender, e);
            return;
        }

        await HandleApkDropAsync(e);
    }

    private async void HandleDragDropAsync(object? sender, DragEventArgs e)
    {
        await HandleApkDropAsync(e);
    }

    private async Task HandleApkDropAsync(DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files)
        {
            await ProcessApkFilesAsync(files);
        }
    }

    private async void HandleBrowseApkClickAsync(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Release APK (*.apk)|*.apk|All files (*.*)|*.*",
            Multiselect = true,
            Title = "Select Release APK"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            await ProcessApkFilesAsync(dialog.FileNames);
        }
    }

    private async Task ProcessApkFilesAsync(IEnumerable<string> files)
    {
        var fileList = files
            .Where(file => !string.IsNullOrWhiteSpace(file))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (fileList.Count == 0)
        {
            return;
        }

        SetBusy(true);

        try
        {
            var tools = GetSelectedTools();
            foreach (var file in fileList)
            {
                if (!IsApk(file))
                {
                    AppendLog($"ERROR Unsupported file type: {file}");
                    continue;
                }

                AppendLog($"INFO  Processing APK: {file}");

                try
                {
                    var result = await Task.Run(() => HashKeyCalculator.FromPackage(file, tools));
                    AddPackageResultRows(result);
                    AppendLog($"OK    {Path.GetFileName(file)}: {result.Certificates.Count} certificate(s), {result.SignatureSource}");
                    if (!string.IsNullOrWhiteSpace(result.AppInfo.Error))
                    {
                        AppendLog($"WARN  {Path.GetFileName(file)}: {result.AppInfo.Error}");
                    }
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
                {
                    AppendLog($"ERROR {file}");
                    AppendLog($"      {ex.Message}");
                }
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void HandleReadKeystoreClickAsync(object? sender, EventArgs e)
    {
        await ReadKeystoreAsync();
    }

    private async Task ReadKeystoreAsync()
    {
        var path = _keystorePath.Text.Trim();
        var password = _keystorePassword.Text;
        var alias = string.IsNullOrWhiteSpace(_keystoreAlias.Text) ? null : _keystoreAlias.Text.Trim();

        SetBusy(true);

        try
        {
            var tools = GetSelectedTools();
            AppendLog($"INFO  Reading keystore: {path}");
            var certificates = await Task.Run(() => AndroidKeystoreReader.Read(path, password, tools, alias));
            AddKeystoreResultRows(path, tools, certificates, GetProjectAppInfoFromFields());
            AppendLog($"OK    {Path.GetFileName(path)}: {certificates.Count} certificate(s)");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            AppendLog($"ERROR {path}");
            AppendLog($"      {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void BrowseKeystore()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Android signing files (*.jks;*.keystore)|*.jks;*.keystore|All files (*.*)|*.*",
            Multiselect = false,
            Title = "Select JKS/Keystore"
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _keystorePath.Text = dialog.FileName;
        }
    }

    private void ScanProjectForKeystores()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择 Android 或 Unity 工程目录"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        ScanProjectForKeystores(dialog.SelectedPath);
    }

    private void ScanProjectForKeystores(string directoryPath)
    {
        _keystoreCandidates.Items.Clear();
        ApplyAndroidProjectInfo(AndroidProjectInfoReader.ReadFromDirectory(directoryPath));
        var gradleConfigs = GradleSigningConfigReader.ReadFromDirectory(directoryPath);
        foreach (var config in gradleConfigs)
        {
            _keystoreCandidates.Items.Add(config);
        }

        if (gradleConfigs.Count > 0)
        {
            var preferred = gradleConfigs.FirstOrDefault(config => config.Name.Equals("release", StringComparison.OrdinalIgnoreCase))
                ?? gradleConfigs[0];
            _keystoreCandidates.SelectedItem = preferred;
            ApplyGradleSigningConfig(preferred);
            AppendLog($"INFO  Found {gradleConfigs.Count} signing config(s) in build.gradle files.");
            foreach (var config in gradleConfigs)
            {
                foreach (var warning in config.Warnings)
                {
                    AppendLog($"WARN  {config.Name}: {warning}");
                }
            }
            return;
        }

        var candidates = Directory.EnumerateFiles(directoryPath, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".jks", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".keystore", StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}Temp{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !path.Contains($"{Path.DirectorySeparatorChar}Library{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Take(200)
            .ToList();

        foreach (var candidate in candidates)
        {
            _keystoreCandidates.Items.Add(candidate);
        }

        if (candidates.Count > 0)
        {
            _keystoreCandidates.SelectedIndex = 0;
            _keystorePath.Text = candidates[0];
            AppendLog($"INFO  Found {candidates.Count} signing file(s) under {directoryPath}");
        }
        else
        {
            AppendLog($"WARN  No .jks/.keystore files found under {directoryPath}");
        }
    }

    private void ReadGradleSigningConfigs(string gradleFilePath)
    {
        _keystoreCandidates.Items.Clear();
        var gradleDirectory = Path.GetDirectoryName(gradleFilePath) ?? Environment.CurrentDirectory;
        var projectRoot = FindProjectRootForGradleFile(gradleDirectory);
        ApplyAndroidProjectInfo(AndroidProjectInfoReader.ReadFromDirectory(projectRoot));
        var gradleConfigs = GradleSigningConfigReader.ReadFromFile(gradleFilePath, projectRoot);

        foreach (var config in gradleConfigs)
        {
            _keystoreCandidates.Items.Add(config);
        }

        if (gradleConfigs.Count == 0)
        {
            AppendLog($"WARN  No signingConfigs found in {gradleFilePath}");
            return;
        }

        var preferred = gradleConfigs.FirstOrDefault(config => config.Name.Equals("release", StringComparison.OrdinalIgnoreCase))
            ?? gradleConfigs[0];
        _keystoreCandidates.SelectedItem = preferred;
        ApplyGradleSigningConfig(preferred);
        AppendLog($"INFO  Found {gradleConfigs.Count} signing config(s) in {gradleFilePath}");
        foreach (var config in gradleConfigs)
        {
            foreach (var warning in config.Warnings)
            {
                AppendLog($"WARN  {config.Name}: {warning}");
            }
        }
    }

    private void RegisterKeystoreDropTargets(Control control)
    {
        control.AllowDrop = true;
        control.DragEnter += HandleDragEnter;
        control.DragDrop += HandleKeystoreDrop;

        foreach (Control child in control.Controls)
        {
            RegisterKeystoreDropTargets(child);
        }
    }

    private void HandleKeystoreDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0)
        {
            return;
        }

        foreach (var path in paths.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            HandleKeystoreDroppedPath(path);
        }
    }

    private void HandleKeystoreDroppedPath(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                AppendLog($"INFO  Dropped project directory: {path}");
                ScanProjectForKeystores(path);
                return;
            }

            if (!File.Exists(path))
            {
                AppendLog($"ERROR Dropped path does not exist: {path}");
                return;
            }

            if (IsGradleBuildFile(path))
            {
                AppendLog($"INFO  Dropped Gradle file: {path}");
                ReadGradleSigningConfigs(path);
                return;
            }

            if (IsKeystoreFile(path))
            {
                _keystorePath.Text = path;
                _keystoreCandidates.Items.Add(path);
                _keystoreCandidates.SelectedItem = path;
                AppendLog($"INFO  Dropped signing file: {path}");
                return;
            }

            AppendLog($"ERROR Unsupported signing tab drop: {path}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            AppendLog($"ERROR {path}");
            AppendLog($"      {ex.Message}");
        }
    }

    private void ApplyGradleSigningConfig(GradleSigningConfig config)
    {
        _keystorePath.Text = config.StoreFilePath ?? "";
        _keystorePassword.Text = config.StorePassword ?? "";
        _keystoreAlias.Text = config.KeyAlias ?? "";
        _keystoreKeyPassword.Text = config.KeyPassword ?? "";
        var filled = new[]
        {
            ("storeFile", !string.IsNullOrWhiteSpace(config.StoreFilePath)),
            ("storePassword", !string.IsNullOrWhiteSpace(config.StorePassword)),
            ("keyAlias", !string.IsNullOrWhiteSpace(config.KeyAlias)),
            ("keyPassword", !string.IsNullOrWhiteSpace(config.KeyPassword))
        }.Where(item => item.Item2).Select(item => item.Item1);

        AppendLog($"INFO  Applied signingConfig '{config.Name}' from {config.GradleFilePath}");
        AppendLog($"INFO  Auto-filled: {string.Join(", ", filled.DefaultIfEmpty("(none)"))}");
        if (!string.IsNullOrWhiteSpace(config.StoreFilePath) && !File.Exists(config.StoreFilePath))
        {
            AppendLog($"WARN  storeFile does not exist: {config.StoreFilePath}");
        }
        else if (string.IsNullOrWhiteSpace(config.StoreFilePath))
        {
            AppendLog($"WARN  signingConfig '{config.Name}' has no resolvable storeFile.");
        }
    }

    private void ApplyAndroidProjectInfo(AndroidAppInfo appInfo)
    {
        _currentProjectAppInfo = appInfo;
        _projectPackageName.Text = appInfo.PackageName ?? "";
        _projectClassName.Text = appInfo.ClassName ?? "";

        if (!string.IsNullOrWhiteSpace(appInfo.PackageName) || !string.IsNullOrWhiteSpace(appInfo.ClassName))
        {
            AppendLog($"INFO  Project PackageName: {appInfo.PackageName ?? "(not found)"}");
            AppendLog($"INFO  Project ClassName: {appInfo.ClassName ?? "(not found)"}");
        }

        if (!string.IsNullOrWhiteSpace(appInfo.Error))
        {
            AppendLog($"WARN  {appInfo.Error}");
        }
    }

    private AndroidAppInfo GetProjectAppInfoFromFields()
    {
        var packageName = string.IsNullOrWhiteSpace(_projectPackageName.Text) ? _currentProjectAppInfo?.PackageName : _projectPackageName.Text.Trim();
        var className = string.IsNullOrWhiteSpace(_projectClassName.Text) ? _currentProjectAppInfo?.ClassName : _projectClassName.Text.Trim();

        return new AndroidAppInfo(
            packageName,
            className,
            className,
            _currentProjectAppInfo?.ManifestSource ?? "Android project",
            _currentProjectAppInfo?.Error);
    }

    private void TogglePasswordVisibility()
    {
        var hide = !_showPasswords.Checked;
        _keystorePassword.UseSystemPasswordChar = hide;
        _keystoreKeyPassword.UseSystemPasswordChar = hide;
    }

    private static string FindProjectRootForGradleFile(string gradleDirectory)
    {
        var current = new DirectoryInfo(gradleDirectory);
        while (current.Exists)
        {
            if (File.Exists(Path.Combine(current.FullName, "settings.gradle"))
                || File.Exists(Path.Combine(current.FullName, "settings.gradle.kts")))
            {
                return current.FullName;
            }

            if (current.Parent is null)
            {
                break;
            }

            current = current.Parent;
        }

        return Directory.GetParent(gradleDirectory)?.FullName ?? gradleDirectory;
    }

    private AndroidOfficialTools GetSelectedTools()
    {
        if (_unitySelector.SelectedItem is AndroidOfficialTools tools)
        {
            return tools;
        }

        throw new InvalidDataException("未选择 Unity 工具链。请点击刷新，选择一个带 Android Build Support 的 Unity 版本。");
    }

    private void LoadUnityToolchains()
    {
        _unitySelector.Items.Clear();

        foreach (var toolchain in AndroidOfficialToolLocator.FindAll())
        {
            _unitySelector.Items.Add(toolchain);
        }

        if (_unitySelector.Items.Count > 0)
        {
            _unitySelector.SelectedIndex = 0;
            if (_unitySelector.SelectedItem is AndroidOfficialTools selected)
            {
                AppendLog($"INFO  Default Unity toolchain: {selected.DisplayName}");
                AppendLog($"INFO  keytool: {selected.KeyTool}");
                if (!string.IsNullOrWhiteSpace(selected.Aapt))
                {
                    AppendLog($"INFO  aapt: {selected.Aapt}");
                }
            }
        }
        else
        {
            AppendLog("ERROR No Unity Android keytool found under D:\\Unity.");
        }
    }

    private void AddPackageResultRows(PackageHashKeyResult result)
    {
        foreach (var certificate in result.Certificates)
        {
            AddResultRow(
                Path.GetFileName(result.FilePath),
                certificate,
                result.AppInfo.PackageName,
                result.AppInfo.ClassName,
                "",
                result.SignatureSource);
        }

        AutoResizeResultColumns();
    }

    private void AddKeystoreResultRows(
        string path,
        AndroidOfficialTools tools,
        IReadOnlyList<KeystoreCertificateResult> certificates,
        AndroidAppInfo appInfo)
    {
        foreach (var result in certificates)
        {
            AddResultRow(
                Path.GetFileName(path),
                result.Certificate,
                appInfo.PackageName,
                appInfo.ClassName,
                result.Alias,
                $"keystore keytool ({tools.DisplayName})");
        }

        AutoResizeResultColumns();
    }

    private void AddResultRow(
        string source,
        CertificateHashKeyResult certificate,
        string? packageName,
        string? className,
        string? alias,
        string method)
    {
        var item = new ListViewItem(source);
        item.SubItems.Add(certificate.FacebookHashKey);
        item.SubItems.Add(packageName ?? "");
        item.SubItems.Add(className ?? "");
        item.SubItems.Add(alias ?? "");
        item.SubItems.Add(FormatSha1(certificate.Sha1Fingerprint));
        item.SubItems.Add(method);
        item.SubItems.Add(certificate.Subject ?? "");
        item.Tag = certificate.FacebookHashKey;
        _results.Items.Add(item);
    }

    private void AutoResizeResultColumns()
    {
        foreach (ColumnHeader column in _results.Columns)
        {
            column.Width = -2;
            if (column.Width < 130)
            {
                column.Width = 130;
            }
        }
    }

    private void CopySelectedResults()
    {
        var items = _results.SelectedItems
            .Cast<ListViewItem>()
            .ToList();

        if (items.Count == 0)
        {
            AppendLog("ERROR No selected result to copy.");
            return;
        }

        Clipboard.SetText(FormatResultItems(items));
        SetStatus($"Copied {items.Count} result(s)");
    }

    private void CopyAllResults()
    {
        var items = _results.Items
            .Cast<ListViewItem>()
            .ToList();

        if (items.Count == 0)
        {
            AppendLog("ERROR No result to copy.");
            return;
        }

        Clipboard.SetText(FormatResultItems(items));
        SetStatus($"Copied {items.Count} result(s)");
    }

    private string FormatResultItems(IEnumerable<ListViewItem> items)
    {
        return string.Join(
            Environment.NewLine + Environment.NewLine,
            items.Select(FormatResultItem).Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    private string FormatResultItem(ListViewItem item)
    {
        var lines = new List<string>();
        for (var i = 0; i < _results.Columns.Count && i < item.SubItems.Count; i++)
        {
            var value = item.SubItems[i].Text;
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            lines.Add($"{_results.Columns[i].Text}: {value}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private void AppendLog(string message)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    private void SetBusy(bool busy)
    {
        UseWaitCursor = busy;
        _browseApkButton.Enabled = !busy;
        _browseKeystoreButton.Enabled = !busy;
        _scanProjectButton.Enabled = !busy;
        _readKeystoreButton.Enabled = !busy;
        SetStatus(busy ? "Processing..." : "Ready");
    }

    private void SetStatus(string message)
    {
        _statusLabel.Text = message;
    }

    private static Label MakeLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(31, 41, 55)
        };
    }

    private static void ConfigurePrimaryButton(Button button, string text)
    {
        button.Text = text;
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Color.FromArgb(52, 111, 219);
        button.ForeColor = Color.White;
        button.FlatAppearance.BorderSize = 0;
        button.Margin = new Padding(8, 6, 0, 6);
    }

    private static void ConfigureSecondaryButton(Button button, string text)
    {
        button.Text = text;
        button.AutoSize = false;
        button.Size = new Size(118, 30);
        button.Margin = new Padding(8, 0, 0, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.BackColor = Color.White;
        button.ForeColor = Color.FromArgb(31, 41, 55);
        button.FlatAppearance.BorderColor = Color.FromArgb(204, 213, 225);
    }

    private static bool IsApk(string file)
    {
        return Path.GetExtension(file).Equals(".apk", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsGradleBuildFile(string file)
    {
        var name = Path.GetFileName(file);
        return name.Equals("build.gradle", StringComparison.OrdinalIgnoreCase)
            || name.Equals("build.gradle.kts", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsKeystoreFile(string file)
    {
        var extension = Path.GetExtension(file);
        return extension.Equals(".jks", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".keystore", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatSha1(string sha1)
    {
        return string.Join(":", Enumerable.Range(0, sha1.Length / 2).Select(i => sha1.Substring(i * 2, 2)));
    }
}
