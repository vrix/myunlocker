using System.ComponentModel;
using System.Diagnostics;

namespace MyUnlocker;

public sealed class MainForm : Form
{
    private readonly TextBox _path = new() { Dock = DockStyle.Fill, PlaceholderText = "选择或拖入无法删除的文件/目录" };
    private readonly Button _browse = new() { Text = "浏览…", AutoSize = true };
    private readonly Button _browseFolder = new() { Text = "选择目录…", AutoSize = true };
    private readonly Button _scan = new() { Text = "查找占用", AutoSize = true };
    private readonly Button _kill = new() { Text = "结束选中进程", AutoSize = true, Enabled = false };
    private readonly Button _delete = new() { Text = "删除目标", AutoSize = true };
    private readonly Button _killAndDelete = new() { Text = "解锁并删除", AutoSize = true, BackColor = Color.FromArgb(218, 70, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
    private readonly Button _installMenu = new() { Text = "添加右键菜单", AutoSize = true };
    private readonly Button _removeMenu = new() { Text = "移除右键菜单", AutoSize = true };
    private readonly Button _about = new() { Text = "关于", AutoSize = true };
    private readonly ListView _processes = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.DimGray };

    public MainForm(string? initialPath)
    {
        Text = $"MyUnlocker {Application.ProductVersion}";
        MinimumSize = new Size(720, 430);
        Size = new Size(820, 500);
        StartPosition = FormStartPosition.CenterScreen;

        _processes.Columns.Add("程序", 250);
        _processes.Columns.Add("PID", 90);
        _processes.Columns.Add("进程名", 180);
        _processes.Columns.Add("类型", 120);
        _processes.ItemChecked += (_, _) => BeginInvoke(() => _kill.Enabled = _processes.CheckedItems.Count > 0);

        var pathRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, Padding = new Padding(0, 0, 0, 8) };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathRow.Controls.Add(_path, 0, 0);
        pathRow.Controls.Add(_browse, 1, 0);
        pathRow.Controls.Add(_browseFolder, 2, 0);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 8, 0, 8) };
        actions.Controls.AddRange([_scan, _kill, _delete, _killAndDelete, _installMenu, _removeMenu, _about]);

        var header = new Label
        {
            Text = "占用此目标的进程",
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Padding = new Padding(0, 5, 0, 5)
        };

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown };
        footer.Controls.Add(_status);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 5
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pathRow.Dock = DockStyle.Fill;
        actions.Dock = DockStyle.Fill;
        header.Dock = DockStyle.Fill;
        footer.Dock = DockStyle.Fill;
        content.Controls.Add(pathRow, 0, 0);
        content.Controls.Add(actions, 0, 1);
        content.Controls.Add(header, 0, 2);
        content.Controls.Add(_processes, 0, 3);
        content.Controls.Add(footer, 0, 4);
        Controls.Add(content);

        _browse.Click += (_, _) => Browse();
        _browseFolder.Click += (_, _) => BrowseFolder();
        _scan.Click += async (_, _) => await ScanAsync();
        _kill.Click += async (_, _) => await KillSelectedAsync(deleteAfter: false);
        _delete.Click += async (_, _) => await DeleteTargetAsync();
        _killAndDelete.Click += async (_, _) => await KillSelectedAsync(deleteAfter: true);
        _installMenu.Click += (_, _) => RegisterContextMenu();
        _removeMenu.Click += (_, _) => UnregisterContextMenu();
        _about.Click += (_, _) => ShowAbout();
        _path.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Enter) await ScanAsync(); };
        EnableManagedDrop(this);

        if (!string.IsNullOrWhiteSpace(initialPath))
            _path.Text = MappedPathResolver.Resolve(initialPath);
        UpdateContextMenuButtons();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (TargetOperations.Exists(_path.Text))
            await ScanAsync();
    }

    private void EnableManagedDrop(Control control)
    {
        control.AllowDrop = true;
        control.DragEnter += (_, e) =>
            e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        control.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
                SelectDroppedPath(files[0]);
        };
        foreach (Control child in control.Controls)
            EnableManagedDrop(child);
    }

    private void SelectDroppedPath(string path)
    {
        BeginInvoke(new Action(async () =>
        {
            _path.Text = path;
            await ScanAsync();
        }));
    }

    private void Browse()
    {
        using var dialog = new OpenFileDialog { Title = "选择无法删除的文件", CheckFileExists = false };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _path.Text = dialog.FileName;
    }

    private void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog { Description = "选择无法删除的目录", UseDescriptionForTitle = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            _path.Text = dialog.SelectedPath;
    }

    private async Task ScanAsync()
    {
        var path = MappedPathResolver.Resolve(_path.Text);
        _path.Text = path;
        if (!TargetOperations.Exists(path))
        {
            MessageBox.Show(this, "目标不存在，或当前账户无法访问该位置。请检查网络连接和共享权限。", "无法访问目标", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetBusy(true, "正在查找占用进程…");
        try
        {
            var found = await Task.Run(() => LockDetector.FindLockingProcesses(path));
            _processes.Items.Clear();
            foreach (var process in found)
            {
                var item = new ListViewItem([process.DisplayName, process.ProcessId.ToString(), process.Name, process.Type])
                {
                    Tag = process,
                    Checked = true
                };
                _processes.Items.Add(item);
            }
            _status.Text = found.Count > 0
                ? $"找到 {found.Count} 个占用进程。"
                : path.StartsWith(@"\\", StringComparison.Ordinal)
                    ? "未发现本机占用进程；服务器或其他电脑上的占用需在文件服务器端处理。"
                    : "未发现进程占用；目标仍可能受只读属性或访问权限限制，删除时会自动清除只读属性。";
        }
        catch (Exception ex)
        {
            ShowError("查找失败", ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task KillSelectedAsync(bool deleteAfter)
    {
        var selected = _processes.CheckedItems.Cast<ListViewItem>()
            .Select(item => (LockingProcess)item.Tag!)
            .ToArray();

        if (selected.Length > 0)
        {
            var names = string.Join(Environment.NewLine, selected.Select(p => $"• {p.DisplayName} (PID {p.ProcessId})"));
            var message = $"将强制结束以下进程，未保存的数据可能丢失：{Environment.NewLine}{Environment.NewLine}{names}";
            if (MessageBox.Show(this, message, "确认结束进程", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            SetBusy(true, "正在结束进程…");
            var failures = new List<string>();
            var needsElevation = new List<LockingProcess>();
            await Task.Run(() =>
            {
                foreach (var process in selected)
                {
                    try { TargetOperations.Kill(process.ProcessId); }
                    catch (Exception ex) when (ElevatedOperations.IsAccessDenied(ex)) { needsElevation.Add(process); }
                    catch (Exception ex) { failures.Add($"{process.DisplayName}: {ex.Message}"); }
                }
            });
            if (needsElevation.Count > 0)
            {
                _status.Text = "部分进程需要管理员权限，等待 UAC 授权…";
                var elevated = await Task.Run(() => ElevatedOperations.Kill(needsElevation.Select(process => process.ProcessId)));
                if (elevated != ElevatedOperationResult.Succeeded)
                    failures.Add(ElevatedOperations.GetFailureMessage(elevated));
            }
            SetBusy(false);

            if (failures.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, failures), "部分进程无法结束", MessageBoxButtons.OK, MessageBoxIcon.Error);
                await ScanAsync();
                return;
            }
        }

        if (deleteAfter)
            await DeleteTargetAsync();
        else
            await ScanAsync();
    }

    private async Task DeleteTargetAsync()
    {
        var path = MappedPathResolver.Resolve(_path.Text);
        _path.Text = path;
        if (!TargetOperations.Exists(path))
        {
            _status.Text = "目标已不存在。";
            return;
        }

        var kind = Directory.Exists(path) ? "目录及其全部内容" : "文件";
        if (MessageBox.Show(this, $"确定永久删除此{kind}吗？{Environment.NewLine}{Environment.NewLine}{path}", "确认删除", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
            return;

        SetBusy(true, "正在清除只读属性并删除目标…");
        try
        {
            await Task.Run(() => TargetOperations.Delete(path));
            SetBusy(false);
            ShowDeleteSuccess();
        }
        catch (Exception ex) when (ElevatedOperations.IsAccessDenied(ex))
        {
            _status.Text = "删除需要管理员权限，等待 UAC 授权…";
            var elevated = await Task.Run(() => ElevatedOperations.Delete(path));
            SetBusy(false);
            if (elevated == ElevatedOperationResult.Succeeded)
                ShowDeleteSuccess();
            else
                ShowError("删除失败", new InvalidOperationException(ElevatedOperations.GetFailureMessage(elevated), ex));
        }
        catch (Exception ex)
        {
            SetBusy(false);
            ShowError("删除失败", ex);
        }
    }

    private void ShowDeleteSuccess()
    {
        _processes.Items.Clear();
        _status.Text = "删除成功。";
        MessageBox.Show(this, "目标已删除。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RegisterContextMenu()
    {
        try
        {
            ShellIntegration.Register(Environment.ProcessPath!);
            UpdateContextMenuButtons();
            _status.Text = "右键菜单已添加；Windows 11 中请在“显示更多选项”里查看。";
        }
        catch (Exception ex)
        {
            ShowError("添加右键菜单失败", ex);
        }
    }

    private void ShowAbout()
    {
        MessageBox.Show(this,
            $"MyUnlocker\n版本：{Application.ProductVersion}\n\n作者：vrix.yan\n邮箱：vrix@163.com\n版权：© 2026 cn.damaho",
            "关于 MyUnlocker",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void UnregisterContextMenu()
    {
        try
        {
            ShellIntegration.Unregister();
            UpdateContextMenuButtons();
            _status.Text = "右键菜单已移除。";
        }
        catch (Exception ex)
        {
            ShowError("移除右键菜单失败", ex);
        }
    }

    private void UpdateContextMenuButtons()
    {
        var registered = ShellIntegration.IsRegistered(Environment.ProcessPath!);
        _installMenu.Enabled = !registered;
        _removeMenu.Enabled = registered;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        UseWaitCursor = busy;
        _browse.Enabled = !busy;
        _browseFolder.Enabled = !busy;
        _scan.Enabled = !busy;
        _delete.Enabled = !busy;
        _killAndDelete.Enabled = !busy;
        _kill.Enabled = !busy && _processes.CheckedItems.Count > 0;
        if (status is not null) _status.Text = status;
    }

    private void ShowError(string title, Exception ex)
    {
        MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        _status.Text = title + "。";
    }

}
