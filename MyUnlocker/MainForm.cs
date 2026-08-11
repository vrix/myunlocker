using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace MyUnlocker;

public sealed class MainForm : Form
{
    private static readonly Color CanvasColor = Color.FromArgb(247, 248, 250);
    private static readonly Color BorderColor = Color.FromArgb(215, 220, 225);
    private static readonly Color PrimaryColor = Color.FromArgb(0, 126, 154);
    private static readonly Color DangerColor = Color.FromArgb(232, 56, 66);
    private static readonly Color TextColor = Color.FromArgb(35, 39, 43);
    private static readonly Color MutedColor = Color.FromArgb(105, 112, 119);

    private readonly TextBox _path = new()
    {
        BorderStyle = BorderStyle.None,
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        AutoSize = false,
        Height = 34,
        Font = new Font("Segoe UI", 12.5F),
        PlaceholderText = "选择或拖入无法删除的文件/目录"
    };
    private readonly RoundedButton _browse = CreateButton("选择文件", PrimaryColor, Color.White, PrimaryColor, 142);
    private readonly RoundedButton _browseFolder = CreateButton("选择文件夹", Color.White, TextColor, BorderColor, 142);
    private readonly RoundedButton _scan = CreateButton("扫描占用", PrimaryColor, Color.White, PrimaryColor, 142, icon: ButtonIcon.Search);
    private readonly RoundedButton _kill = CreateButton("结束选中进程", Color.White, TextColor, BorderColor, 164, icon: ButtonIcon.Stop);
    private readonly RoundedButton _killAndDelete = CreateButton("解锁并删除", DangerColor, Color.White, DangerColor, 154, icon: ButtonIcon.Delete);
    private readonly RoundedButton _contextMenuButton = CreateButton("右键菜单", Color.White, TextColor, BorderColor, 104, 38);
    private readonly RoundedButton _about = CreateButton("关于", Color.White, TextColor, BorderColor, 72, 38);
    private readonly RoundedLabel _scanBadge = new()
    {
        Text = "✓  扫描完成",
        AutoSize = true,
        BackColor = Color.FromArgb(235, 248, 249),
        ForeColor = Color.FromArgb(12, 125, 139),
        BorderColor = Color.FromArgb(199, 229, 232),
        CornerRadius = 16,
        Font = new Font("Segoe UI Semibold", 10.5F),
        Padding = new Padding(12, 7, 12, 7),
        Margin = new Padding(14, 9, 0, 0),
        Visible = false
    };
    private readonly DataGridView _processes = new()
    {
        Dock = DockStyle.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoGenerateColumns = false,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None,
        CellBorderStyle = DataGridViewCellBorderStyle.Single,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
        ColumnHeadersHeight = 60,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        EnableHeadersVisualStyles = false,
        GridColor = Color.FromArgb(229, 232, 235),
        MultiSelect = false,
        RowHeadersVisible = false,
        RowTemplate = { Height = 70 },
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        ShowCellToolTips = true,
        BackColor = Color.White,
        ForeColor = TextColor,
        Font = new Font("Segoe UI", 11.5F)
    };
    private readonly Label _status = new()
    {
        AutoEllipsis = true,
        Dock = DockStyle.Fill,
        ForeColor = TextColor,
        Font = new Font("Segoe UI", 9.5F),
        TextAlign = ContentAlignment.MiddleLeft,
        Text = "请选择或拖入需要检查的文件或文件夹。"
    };
    private readonly ToolStripMenuItem _installMenu = new("添加右键菜单");
    private readonly ToolStripMenuItem _removeMenu = new("移除右键菜单");
    private readonly Dictionary<int, Bitmap> _processIcons = [];

    public MainForm(string? initialPath)
    {
        Text = $"MyUnlocker {Application.ProductVersion}";
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI", 10F);
        ForeColor = TextColor;
        BackColor = CanvasColor;
        MinimumSize = new Size(1100, 700);
        Size = new Size(1280, 820);
        StartPosition = FormStartPosition.CenterScreen;

        ConfigureProcessGrid();

        var targetCard = BuildTargetCard();
        var processCard = BuildProcessCard();
        var footer = BuildFooter();
        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = CanvasColor,
            Padding = new Padding(28, 26, 28, 12),
            ColumnCount = 1,
            RowCount = 3
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        content.Controls.Add(targetCard, 0, 0);
        content.Controls.Add(processCard, 0, 1);
        content.Controls.Add(footer, 0, 2);
        Controls.Add(content);

        var contextMenu = new ContextMenuStrip { Font = Font };
        contextMenu.Items.AddRange([_installMenu, _removeMenu]);
        _contextMenuButton.Click += (_, _) => contextMenu.Show(_contextMenuButton, new Point(0, _contextMenuButton.Height));
        _browse.Click += (_, _) => Browse();
        _browseFolder.Click += (_, _) => BrowseFolder();
        _scan.Click += async (_, _) => await ScanAsync();
        _kill.Click += async (_, _) => await KillSelectedAsync(deleteAfter: false);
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

    private CardPanel BuildTargetCard()
    {
        var title = new Label
        {
            Text = "选择目标",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 18F),
            ForeColor = TextColor,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var pathBorder = new RoundedPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            MinimumSize = new Size(0, 56),
            MaximumSize = new Size(0, 56),
            BackColor = Color.White,
            BorderColor = Color.FromArgb(169, 177, 185),
            CornerRadius = 8,
            Padding = new Padding(16, 16, 16, 10),
            Margin = new Padding(0, 0, 14, 0)
        };
        pathBorder.Controls.Add(_path);
        void PositionPathBox()
        {
            const int horizontalInset = 16;
            const int height = 34;
            _path.Bounds = new Rectangle(
                horizontalInset,
                Math.Max(1, (pathBorder.ClientSize.Height - height) / 2 + 3),
                Math.Max(1, pathBorder.ClientSize.Width - horizontalInset * 2),
                height);
        }
        pathBorder.SizeChanged += (_, _) => PositionPathBox();
        PositionPathBox();

        var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 3, Margin = Padding.Empty };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
        pathRow.Controls.Add(pathBorder, 0, 0);
        pathRow.Controls.Add(_browse, 1, 0);
        pathRow.Controls.Add(_browseFolder, 2, 0);

        var dropZone = new DashedPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 16, 0, 0), Padding = new Padding(4) };
        dropZone.Controls.Add(new Label
        {
            Text = "⇩   拖入文件或文件夹，自动开始扫描",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(130, 136, 142),
            Font = new Font("Segoe UI", 12F),
            TextAlign = ContentAlignment.MiddleCenter
        });

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(pathRow, 0, 1);
        layout.Controls.Add(dropZone, 0, 2);

        var card = CreateCard(new Padding(26, 18, 26, 22), new Padding(0, 0, 0, 12));
        card.Controls.Add(layout);
        return card;
    }

    private CardPanel BuildProcessCard()
    {
        var titleRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        titleRow.Controls.Add(new Label
        {
            Text = "占用此目标的进程",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 17F),
            ForeColor = TextColor,
            Margin = new Padding(0, 7, 0, 0)
        });
        titleRow.Controls.Add(_scanBadge);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        actions.Controls.AddRange([_scan, _kill, _killAndDelete]);

        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(titleRow, 0, 0);
        header.Controls.Add(actions, 1, 0);

        var gridBorder = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderColor = Color.FromArgb(211, 216, 221),
            CornerRadius = 10,
            Padding = new Padding(2)
        };
        gridBorder.Controls.Add(_processes);
        AddEdgeBorders(gridBorder, gridBorder.BorderColor);
        void UpdateGridRegion()
        {
            if (_processes.Width <= 1 || _processes.Height <= 1) return;
            using var path = RoundedPanel.CreatePath(
                new Rectangle(0, 0, _processes.Width - 1, _processes.Height - 1),
                8);
            _processes.Region = new Region(path);
        }
        _processes.SizeChanged += (_, _) => UpdateGridRegion();
        UpdateGridRegion();

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.Transparent, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(gridBorder, 0, 1);

        var card = CreateCard(new Padding(26, 18, 26, 26), new Padding(0, 12, 0, 10));
        card.Controls.Add(layout);
        return card;
    }

    private Control BuildFooter()
    {
        var statusRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
        statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        statusRow.Controls.Add(new Label
        {
            Text = "●",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(20, 184, 166),
            Font = new Font("Segoe UI", 12F),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        statusRow.Controls.Add(_status, 1, 0);

        var right = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = Padding.Empty
        };
        right.Controls.Add(new Label
        {
            Text = "vrix.yan  ·  vrix@163.com  ·  © 2026 cn.damaho",
            AutoSize = true,
            ForeColor = MutedColor,
            Margin = new Padding(0, 9, 12, 0)
        });
        right.Controls.Add(_contextMenuButton);
        right.Controls.Add(_about);

        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        footer.Controls.Add(statusRow, 0, 0);
        footer.Controls.Add(right, 1, 0);
        return footer;
    }

    private static CardPanel CreateCard(Padding padding, Padding margin) => new()
    {
        Dock = DockStyle.Fill,
        Padding = padding,
        Margin = margin
    };

    private static void AddEdgeBorders(Control host, Color color)
    {
        var edges = Enumerable.Range(0, 4)
            .Select(_ => new Panel { BackColor = color, TabStop = false })
            .ToArray();
        void PositionEdges()
        {
            const int cornerInset = 9;
            edges[0].Bounds = new Rectangle(cornerInset, 0, Math.Max(1, host.ClientSize.Width - cornerInset * 2), 1);
            edges[1].Bounds = new Rectangle(cornerInset, Math.Max(0, host.ClientSize.Height - 2), Math.Max(1, host.ClientSize.Width - cornerInset * 2), 1);
            edges[2].Bounds = new Rectangle(0, cornerInset, 1, Math.Max(1, host.ClientSize.Height - cornerInset * 2));
            edges[3].Bounds = new Rectangle(Math.Max(0, host.ClientSize.Width - 1), cornerInset, 1, Math.Max(1, host.ClientSize.Height - cornerInset * 2));
        }
        host.Controls.AddRange(edges);
        foreach (var edge in edges)
            edge.BringToFront();
        host.SizeChanged += (_, _) => PositionEdges();
        PositionEdges();
    }

    private static RoundedButton CreateButton(string text, Color backColor, Color foreColor, Color borderColor, int width, int height = 52, ButtonIcon icon = ButtonIcon.None) => new()
    {
        Text = text,
        Width = width,
        Height = height,
        BackColor = backColor,
        ForeColor = foreColor,
        BorderColor = borderColor,
        Font = new Font("Segoe UI Semibold", 10F),
        Margin = new Padding(6, 0, 0, 0),
        Cursor = Cursors.Hand,
        Icon = icon
    };

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (TargetOperations.Exists(_path.Text))
            await ScanAsync();
    }

    private void ConfigureProcessGrid()
    {
        _processes.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(250, 250, 250),
            ForeColor = TextColor,
            Font = new Font("Segoe UI Semibold", 11.5F),
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            SelectionBackColor = Color.FromArgb(250, 250, 250),
            SelectionForeColor = TextColor
        };
        _processes.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White,
            ForeColor = TextColor,
            SelectionBackColor = Color.FromArgb(238, 248, 250),
            SelectionForeColor = TextColor,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            WrapMode = DataGridViewTriState.False
        };
        var selectionColumn = new DataGridViewCheckBoxColumn
        {
            Width = 74,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            FlatStyle = FlatStyle.Flat,
            Resizable = DataGridViewTriState.False
        };
        selectionColumn.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        selectionColumn.HeaderCell.Style.Padding = Padding.Empty;
        _processes.Columns.Add(selectionColumn);
        _processes.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "程序", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 34 });
        _processes.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PID", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 19 });
        _processes.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "进程名", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 22 });
        _processes.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "类型", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = 25 });
        _processes.CellPainting += PaintSelectionColumn;
        _processes.CellPainting += PaintProcessCell;
        _processes.CellToolTipTextNeeded += ShowFullCellTextWhenClipped;
        _processes.ColumnHeaderMouseClick += (_, e) =>
        {
            if (e.ColumnIndex != 0) return;
            var check = _processes.Rows.Cast<DataGridViewRow>().Any(row => row.Cells[0].Value is not true);
            foreach (DataGridViewRow row in _processes.Rows)
                row.Cells[0].Value = check;
        };
        _processes.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (_processes.IsCurrentCellDirty)
                _processes.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        _processes.CellValueChanged += (_, e) =>
        {
            if (e.ColumnIndex == 0)
                _kill.Enabled = HasCheckedProcesses();
        };
    }

    private static void PaintSelectionColumn(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != 0 || e.Graphics is not { } graphics) return;
        var parts = DataGridViewPaintParts.Background | DataGridViewPaintParts.Border;
        if (e.RowIndex >= 0)
            parts |= DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Focus;
        e.Paint(e.CellBounds, parts);
        const int size = 22;
        var bounds = new Rectangle(
            e.CellBounds.Left + (e.CellBounds.Width - size) / 2,
            e.CellBounds.Top + (e.CellBounds.Height - size) / 2,
            size,
            size);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedPanel.CreatePath(bounds, 5);
        using var fill = new SolidBrush(Color.White);
        using var pen = new Pen(Color.FromArgb(151, 157, 163), 1.4F);
        graphics.FillPath(fill, path);
        graphics.DrawPath(pen, path);
        if (e.RowIndex >= 0 && e.Value is true)
        {
            using var checkPen = new Pen(PrimaryColor, 2F)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            graphics.DrawLines(checkPen,
            [
                new PointF(bounds.Left + 5F, bounds.Top + 11F),
                new PointF(bounds.Left + 9F, bounds.Top + 15F),
                new PointF(bounds.Left + 17F, bounds.Top + 7F)
            ]);
        }
        e.Handled = true;
    }

    private void PaintProcessCell(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != 1 || e.Graphics is not { } graphics) return;
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border |
            DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Focus);
        var text = Convert.ToString(e.FormattedValue) ?? string.Empty;
        var textX = e.CellBounds.Left + 12;
        if (_processes.Rows[e.RowIndex].Tag is LockingProcess process &&
            _processIcons.TryGetValue(process.ProcessId, out var icon))
        {
            const int iconSize = 32;
            graphics.DrawImage(icon, new Rectangle(
                textX,
                e.CellBounds.Top + (e.CellBounds.Height - iconSize) / 2,
                iconSize,
                iconSize));
            textX += iconSize + 12;
        }
        var selected = (e.State & DataGridViewElementStates.Selected) != 0;
        var color = selected ? _processes.DefaultCellStyle.SelectionForeColor : _processes.DefaultCellStyle.ForeColor;
        TextRenderer.DrawText(
            graphics,
            text,
            e.CellStyle?.Font ?? _processes.Font,
            new Rectangle(textX, e.CellBounds.Top, e.CellBounds.Right - textX - 6, e.CellBounds.Height),
            color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        e.Handled = true;
    }

    private void ShowFullCellTextWhenClipped(object? sender, DataGridViewCellToolTipTextNeededEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex <= 0) return;
        var cell = _processes.Rows[e.RowIndex].Cells[e.ColumnIndex];
        var text = Convert.ToString(cell.FormattedValue);
        if (string.IsNullOrEmpty(text)) return;

        var font = cell.InheritedStyle.Font ?? _processes.Font;
        var requiredWidth = TextRenderer.MeasureText(
            text,
            font,
            Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        var availableWidth = cell.Size.Width - cell.InheritedStyle.Padding.Horizontal - 8;
        if (e.ColumnIndex == 1 && _processes.Rows[e.RowIndex].Tag is LockingProcess process &&
            _processIcons.ContainsKey(process.ProcessId))
            availableWidth -= 44;

        if (requiredWidth > availableWidth)
            e.ToolTipText = text;
    }

    private void ClearProcessIcons()
    {
        foreach (var icon in _processIcons.Values)
            icon.Dispose();
        _processIcons.Clear();
    }

    private void CacheProcessIcon(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            var path = process.MainModule?.FileName;
            if (string.IsNullOrWhiteSpace(path)) return;
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon is not null)
                _processIcons[processId] = icon.ToBitmap();
        }
        catch
        {
            // 受保护进程可能不允许读取可执行文件路径，不影响占用检测。
        }
    }

    private bool HasCheckedProcesses() => _processes.Rows.Cast<DataGridViewRow>()
        .Any(row => row.Cells[0].Value is true);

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

        _scanBadge.Visible = false;
        SetBusy(true, "正在查找占用进程…");
        try
        {
            var found = await Task.Run(() => LockDetector.FindLockingProcesses(path));
            ClearProcessIcons();
            _processes.Rows.Clear();
            foreach (var process in found)
            {
                CacheProcessIcon(process.ProcessId);
                var index = _processes.Rows.Add(true, process.DisplayName, process.ProcessId, process.Name, process.Type);
                _processes.Rows[index].Tag = process;
            }
            _processes.ClearSelection();
            _processes.CurrentCell = null;
            _scanBadge.Visible = true;
            _status.Text = found.Count > 0
                ? $"找到 {found.Count} 个占用进程，请保存工作后再结束进程。"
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
        var selected = _processes.Rows.Cast<DataGridViewRow>()
            .Where(row => row.Cells[0].Value is true)
            .Select(row => (LockingProcess)row.Tag!)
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
        ClearProcessIcons();
        _processes.Rows.Clear();
        _scanBadge.Visible = false;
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
        _killAndDelete.Enabled = !busy;
        _kill.Enabled = !busy && HasCheckedProcesses();
        if (status is not null) _status.Text = status;
    }

    private void ShowError(string title, Exception ex)
    {
        MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        _status.Text = title + "。";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            ClearProcessIcons();
        base.Dispose(disposing);
    }
}

internal enum ButtonIcon
{
    None,
    Search,
    Stop,
    Delete
}

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(247, 248, 250));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var cardBounds = new Rectangle(1, 1, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
        var shadowBounds = new Rectangle(2, 3, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
        using var shadowPath = RoundedPanel.CreatePath(shadowBounds, 14);
        using var cardPath = RoundedPanel.CreatePath(cardBounds, 14);
        using var shadowBrush = new SolidBrush(Color.FromArgb(14, 64, 74, 84));
        using var cardBrush = new SolidBrush(Color.White);
        e.Graphics.FillPath(shadowBrush, shadowPath);
        e.Graphics.FillPath(cardBrush, cardPath);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(1, 1, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
        using var path = RoundedPanel.CreatePath(bounds, 14);
        using var pen = new Pen(Color.FromArgb(223, 227, 231), 1F);
        e.Graphics.DrawPath(pen, path);
    }
}

internal class RoundedPanel : Panel
{
    private int _cornerRadius = 10;
    private Color _borderColor = Color.LightGray;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = value; UpdateRegion(); Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    public RoundedPanel()
    {
        DoubleBuffered = true;
        Resize += (_, _) => UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        using var path = CreatePath(bounds, CornerRadius);
        using var pen = new Pen(BorderColor, 1F);
        e.Graphics.DrawPath(pen, path);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor == Color.Transparent ? Color.White : Parent?.BackColor ?? Color.White);
        var outerBounds = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
        var innerBounds = new Rectangle(2, 2, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
        using var outerPath = CreatePath(outerBounds, CornerRadius);
        using var innerPath = CreatePath(innerBounds, Math.Max(1, CornerRadius - 2));
        using var borderBrush = new SolidBrush(BorderColor);
        using var fillBrush = new SolidBrush(BackColor);
        e.Graphics.FillPath(borderBrush, outerPath);
        e.Graphics.FillPath(fillBrush, innerPath);
    }

    private void UpdateRegion()
    {
        Region = null;
    }

    internal static GraphicsPath CreatePath(Rectangle rectangle, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(rectangle.Width, rectangle.Height));
        var arc = new Rectangle(rectangle.X, rectangle.Y, diameter, diameter);
        path.AddArc(arc, 180, 90);
        arc.X = rectangle.Right - diameter - 1;
        path.AddArc(arc, 270, 90);
        arc.Y = rectangle.Bottom - diameter - 1;
        path.AddArc(arc, 0, 90);
        arc.X = rectangle.X;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class RoundedButton : Button
{
    private Color _borderColor = Color.LightGray;
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ButtonIcon Icon { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; FlatAppearance.BorderColor = value; Invalidate(); }
    }

    public RoundedButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = true;
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var graphics = pevent.Graphics;
        graphics.Clear(GetSurroundingColor());
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var bounds = new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3));
        using var path = RoundedPanel.CreatePath(bounds, 8);
        var background = Enabled
            ? (_pressed ? Blend(BackColor, Color.Black, 0.08F) : _hovered ? Blend(BackColor, Color.White, 0.10F) : BackColor)
            : Blend(BackColor, Color.White, 0.55F);
        var foreground = Enabled ? ForeColor : Color.FromArgb(157, 163, 169);
        using var brush = new SolidBrush(background);
        using var pen = new Pen(Enabled ? BorderColor : Color.FromArgb(225, 228, 232), 1F);
        graphics.FillPath(brush, path);
        graphics.DrawPath(pen, path);

        const int iconSize = 18;
        const int gap = 8;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        var textSize = TextRenderer.MeasureText(graphics, Text, Font, Size.Empty, flags);
        var contentWidth = textSize.Width + (Icon == ButtonIcon.None ? 0 : iconSize + gap);
        var contentX = (Width - contentWidth) / 2;
        var textY = (Height - textSize.Height) / 2;
        if (Icon != ButtonIcon.None)
        {
            DrawIcon(graphics, Icon, foreground, new Rectangle(contentX, (Height - iconSize) / 2, iconSize, iconSize));
            contentX += iconSize + gap;
        }
        TextRenderer.DrawText(graphics, Text, Font, new Point(contentX, textY), foreground, flags);

        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(bounds, -4, -4), foreground, background);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left) _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    private Color GetSurroundingColor()
    {
        for (Control? control = Parent; control is not null; control = control.Parent)
        {
            if (control.BackColor != Color.Transparent)
                return control.BackColor;
        }
        return SystemColors.Control;
    }

    private static Color Blend(Color source, Color target, float amount) => Color.FromArgb(
        source.A,
        (int)(source.R + (target.R - source.R) * amount),
        (int)(source.G + (target.G - source.G) * amount),
        (int)(source.B + (target.B - source.B) * amount));

    private static void DrawIcon(Graphics graphics, ButtonIcon icon, Color color, Rectangle bounds)
    {
        using var pen = new Pen(color, 1.7F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (icon == ButtonIcon.Search)
        {
            graphics.DrawEllipse(pen, bounds.X + 1.5F, bounds.Y + 1.5F, 10.5F, 10.5F);
            graphics.DrawLine(pen, bounds.X + 11F, bounds.Y + 11F, bounds.Right - 1.5F, bounds.Bottom - 1.5F);
        }
        else if (icon == ButtonIcon.Stop)
        {
            graphics.DrawRectangle(pen, bounds.X + 2.5F, bounds.Y + 2.5F, 12.5F, 12.5F);
        }
        else if (icon == ButtonIcon.Delete)
        {
            graphics.DrawLine(pen, bounds.X + 2F, bounds.Y + 4.5F, bounds.Right - 2F, bounds.Y + 4.5F);
            graphics.DrawLine(pen, bounds.X + 6F, bounds.Y + 1.5F, bounds.X + 12F, bounds.Y + 1.5F);
            graphics.DrawRectangle(pen, bounds.X + 4F, bounds.Y + 5F, 10F, 11F);
            graphics.DrawLine(pen, bounds.X + 7F, bounds.Y + 8F, bounds.X + 7F, bounds.Y + 13F);
            graphics.DrawLine(pen, bounds.X + 11F, bounds.Y + 8F, bounds.X + 11F, bounds.Y + 13F);
        }
    }
}

internal sealed class RoundedLabel : Label
{
    private Color _borderColor = Color.Transparent;
    private int _cornerRadius = 10;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor
    {
        get => _borderColor;
        set { _borderColor = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius
    {
        get => _cornerRadius;
        set { _cornerRadius = value; UpdateRegion(); Invalidate(); }
    }

    public RoundedLabel()
    {
        DoubleBuffered = true;
        Resize += (_, _) => UpdateRegion();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedPanel.CreatePath(
            new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3)),
            CornerRadius);
        using var pen = new Pen(BorderColor, 1F);
        e.Graphics.DrawPath(pen, path);
    }

    private void UpdateRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        using var path = RoundedPanel.CreatePath(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius);
        Region = new Region(path);
    }
}

internal sealed class DashedPanel : Panel
{
    public DashedPanel()
    {
        BackColor = Color.FromArgb(250, 251, 252);
        DoubleBuffered = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedPanel.CreatePath(new Rectangle(1, 1, Math.Max(1, Width - 3), Math.Max(1, Height - 3)), 9);
        using var pen = new Pen(Color.FromArgb(181, 187, 193), 1.2F)
        {
            DashStyle = DashStyle.Custom,
            DashPattern = [5F, 4F]
        };
        e.Graphics.DrawPath(pen, path);
    }
}
