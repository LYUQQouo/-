namespace BurningProgControl;

public sealed class MainForm : Form
{
    private readonly TextBox _txtDll = new();
    private readonly TextBox _txtInput = new();
    private readonly TextBox _txtChip = new();
    private readonly TextBox _txtOutput = new();
    private readonly CheckBox _chkCreate = new();
    private readonly TextBox _txtLog = new();
    private readonly Button _btnRun = new();
    private readonly ChecksumService _svc = new();

    public MainForm()
    {
        Text = "BurningProgControl — Checksum Only";
        Width = 860;
        Height = 640;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft JhengHei UI", 9F);
        MinimumSize = new Size(720, 520);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12),
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 210));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        root.Controls.Add(BuildInputs(), 0, 0);

        _btnRun.Text = "計算 Checksum（不燒錄）";
        _btnRun.Dock = DockStyle.Fill;
        _btnRun.BackColor = Color.FromArgb(0, 120, 215);
        _btnRun.ForeColor = Color.White;
        _btnRun.FlatStyle = FlatStyle.Flat;
        _btnRun.Click += async (_, _) => await RunAsync();
        root.Controls.Add(_btnRun, 0, 1);

        var logBox = new GroupBox { Text = "操作紀錄", Dock = DockStyle.Fill };
        _txtLog.Multiline = true;
        _txtLog.ScrollBars = ScrollBars.Both;
        _txtLog.Dock = DockStyle.Fill;
        _txtLog.ReadOnly = true;
        _txtLog.Font = new Font("Consolas", 9F);
        logBox.Controls.Add(_txtLog);
        root.Controls.Add(logBox, 0, 2);

        _txtDll.Text = @"C:\ACROVIEW\MultiAprog\";
        _txtChip.Text = "{ChipName}{AdapterName}";
        _chkCreate.Checked = false;
        AppendBanner();
    }

    private Control BuildInputs()
    {
        var box = new GroupBox
        {
            Text = "設定（本工具只算 checksum，絕不呼叫 StartProject）",
            Dock = DockStyle.Fill,
        };
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            Padding = new Padding(8),
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));

        int r = 0;
        AddBrowseRow(t, r++, "DLL 目錄 :", _txtDll, browseFolder: true);
        AddBrowseRow(t, r++, "輸入檔 :", _txtInput, browseFolder: false,
            filter: "工程/韌體|*.apr;*.apj;*.bin;*.hex;*.s19;*.mot;*.*|所有檔案|*.*");
        AddTextRow(t, r++, "晶片資訊 :", _txtChip);
        AddBrowseRow(t, r++, "暫存 APR 輸出 :", _txtOutput, browseFolder: false, saveMode: true,
            filter: "APR|*.apr|所有檔案|*.*");

        _chkCreate.Text = "從韌體建立暫存工程再算 checksum（勾選時「輸入檔」請選 BIN/HEX）";
        _chkCreate.AutoSize = true;
        t.Controls.Add(_chkCreate, 1, r);
        t.SetColumnSpan(_chkCreate, 2);

        box.Controls.Add(t);
        return box;
    }

    private static void AddTextRow(TableLayoutPanel t, int row, string label, TextBox box)
    {
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        box.Dock = DockStyle.Fill;
        t.Controls.Add(box, 1, row);
        t.SetColumnSpan(box, 2);
    }

    private void AddBrowseRow(
        TableLayoutPanel t,
        int row,
        string label,
        TextBox box,
        bool browseFolder,
        bool saveMode = false,
        string? filter = null)
    {
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        box.Dock = DockStyle.Fill;
        t.Controls.Add(box, 1, row);
        var btn = new Button { Text = "瀏覽...", Dock = DockStyle.Fill };
        btn.Click += (_, _) =>
        {
            if (browseFolder)
            {
                using var dlg = new FolderBrowserDialog { SelectedPath = box.Text };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    box.Text = dlg.SelectedPath;
                return;
            }

            if (saveMode)
            {
                using var dlg = new SaveFileDialog
                {
                    Title = "暫存工程輸出路徑",
                    Filter = filter ?? "所有檔案|*.*",
                    FileName = string.IsNullOrWhiteSpace(box.Text) ? "checksum_temp.apr" : Path.GetFileName(box.Text),
                };
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    box.Text = dlg.FileName;
                return;
            }

            using var open = new OpenFileDialog
            {
                Title = "選擇輸入檔（必須實際存在）",
                Filter = filter ?? "所有檔案|*.*",
                CheckFileExists = true,
            };
            if (open.ShowDialog(this) == DialogResult.OK)
                box.Text = open.FileName;
        };
        t.Controls.Add(btn, 2, row);
    }

    private void AppendBanner()
    {
        AppendLog("用途：透過 ProgCtrl.dll 離線載入 APR（或由韌體建暫存工程）後呼叫 GetChecksum。");
        AppendLog("不會燒錄、不會 StartProject。");
        AppendLog("若 LoadProjectWithLot 失敗：會自動試 LoadProject，再試同目錄韌體建暫存工程。");
        AppendLog("");
    }

    private async Task RunAsync()
    {
        _btnRun.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var dll = _txtDll.Text;
            var input = _txtInput.Text;
            var create = _chkCreate.Checked;
            var chip = _txtChip.Text;
            var output = _txtOutput.Text;

            await Task.Run(() => _svc.Run(dll, input, create, chip, output, msg =>
            {
                if (IsDisposed) return;
                BeginInvoke(() => AppendLog(msg));
            }));

            AppendLog("完成。");
        }
        catch (Exception ex)
        {
            AppendLog("錯誤：" + ex);
            MessageBox.Show(this, ex.Message, "計算失敗", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            _btnRun.Enabled = true;
        }
    }

    private void AppendLog(string line)
    {
        _txtLog.AppendText(line + Environment.NewLine);
    }
}
