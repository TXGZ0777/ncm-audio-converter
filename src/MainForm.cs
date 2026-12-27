using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace NcmAudioConverter
{
    internal enum RowState { Pending, Working, Done, Skipped, Failed, Cancelled }

    internal sealed class ProgressMessage
    {
        public int Index;
        public RowState State;
        public string RowText;
        public string Tooltip;
        public string Headline;
        public string OutputPath;
    }

    internal sealed class ConversionJob
    {
        public int Index;
        public string InputPath;
        public string OutputDirectory;
        public bool AsWav;
        public bool Overwrite;
        public string DisplayName;
    }

    internal sealed class MainForm : Form
    {
        private readonly string[] _initialPaths;
        private readonly List<string> _files = new List<string>();
        private readonly List<RowState> _rowStates = new List<RowState>();
        private readonly NcmConverterService _service = new NcmConverterService();
        private BackgroundWorker _worker;
        private bool _running;
        private volatile bool _cancelRequested;
        private string _lastOutputPath;
        private Icon _windowIcon;

        private LogoControl _logo;
        private Label _titleLabel;
        private Label _subtitleLabel;
        private Label _localBadge;
        private Label _modeLabel;
        private Panel _modePanel;
        private ModeOption _mp3Mode;
        private ModeOption _wavMode;
        private Label _hintLabel;
        private DropZone _dropZone;
        private Panel _listPanel;
        private ListView _fileList;
        private ColumnHeader _nameColumn;
        private ColumnHeader _sizeColumn;
        private ColumnHeader _statusColumn;
        private CheckBox _overwriteCheck;
        private Label _outputNote;
        private LinkLabel _clearLink;
        private LinkLabel _openFolderLink;
        private SlimProgressBar _progress;
        private Label _statusLabel;
        private RoundedButton _startButton;
        private RoundedButton _cancelButton;

        public MainForm(string[] initialPaths)
        {
            _initialPaths = initialPaths ?? new string[0];
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Text = "NCM 音频转换器";
            ClientSize = new Size(880, 680);
            MinimumSize = new Size(840, 630);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            DoubleBuffered = true;
            try
            {
                _windowIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (_windowIcon != null) Icon = _windowIcon;
            }
            catch { }

            BuildUi();
            WireEvents();
            EnableDropTargets(this);
        }

        private void BuildUi()
        {
            _logo = new LogoControl();
            _logo.Location = new Point(26, 16);
            _logo.Size = new Size(48, 48);

            _titleLabel = new Label();
            _titleLabel.AutoSize = true;
            _titleLabel.Text = "NCM 音频转换器";
            _titleLabel.Font = new Font("Microsoft YaHei UI", 19.5f, FontStyle.Bold, GraphicsUnit.Point);
            _titleLabel.ForeColor = Theme.Text;
            _titleLabel.BackColor = Theme.Background;
            _titleLabel.Location = new Point(84, 12);

            _subtitleLabel = new Label();
            _subtitleLabel.AutoSize = true;
            _subtitleLabel.Text = "拖入网易云 NCM 文件，保持原文件名，转换为 MP3 或 WAV";
            _subtitleLabel.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            _subtitleLabel.ForeColor = Theme.Muted;
            _subtitleLabel.BackColor = Theme.Background;
            _subtitleLabel.Location = new Point(87, 51);

            _localBadge = new Label();
            _localBadge.Text = "本地处理 · 文件不上传";
            _localBadge.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Regular, GraphicsUnit.Point);
            _localBadge.ForeColor = Color.FromArgb(59, 100, 214);
            _localBadge.BackColor = Color.FromArgb(232, 239, 255);
            _localBadge.TextAlign = ContentAlignment.MiddleCenter;
            _localBadge.Size = new Size(156, 28);
            _localBadge.Location = new Point(696, 25);
            _localBadge.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _modeLabel = new Label();
            _modeLabel.AutoSize = true;
            _modeLabel.Text = "输出格式";
            _modeLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold, GraphicsUnit.Point);
            _modeLabel.ForeColor = Theme.Muted;
            _modeLabel.BackColor = Theme.Background;
            _modeLabel.Location = new Point(28, 91);

            _modePanel = new Panel();
            _modePanel.BackColor = Theme.Background;
            _modePanel.Location = new Point(28, 112);
            _modePanel.Size = new Size(474, 44);

            _mp3Mode = new ModeOption();
            _mp3Mode.Text = "MP3 · 320 kbps";
            _mp3Mode.Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold, GraphicsUnit.Point);
            _mp3Mode.Location = new Point(0, 0);
            _mp3Mode.Size = new Size(228, 44);
            _mp3Mode.Checked = true;
            _mp3Mode.TabIndex = 0;

            _wavMode = new ModeOption();
            _wavMode.Text = "WAV · PCM 16-bit";
            _wavMode.Font = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold, GraphicsUnit.Point);
            _wavMode.Location = new Point(240, 0);
            _wavMode.Size = new Size(228, 44);
            _wavMode.TabIndex = 1;
            _modePanel.Controls.Add(_mp3Mode);
            _modePanel.Controls.Add(_wavMode);

            _hintLabel = new Label();
            _hintLabel.AutoSize = false;
            _hintLabel.Text = "MP3：源为 MP3 时直接无损提取；FLAC 转码为 320 kbps\r\nWAV：转为 PCM 16-bit，适合无损保存与兼容播放";
            _hintLabel.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _hintLabel.ForeColor = Theme.Muted;
            _hintLabel.BackColor = Theme.Background;
            _hintLabel.Location = new Point(530, 113);
            _hintLabel.Size = new Size(322, 46);
            _hintLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _hintLabel.AutoEllipsis = true;

            _dropZone = new DropZone();
            _dropZone.Location = new Point(28, 171);
            _dropZone.Size = new Size(824, 116);
            _dropZone.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _dropZone.TabIndex = 2;

            _listPanel = new Panel();
            _listPanel.BackColor = Theme.Surface;
            _listPanel.Location = new Point(28, 301);
            _listPanel.Size = new Size(824, 198);
            _listPanel.Padding = new Padding(1);
            _listPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _fileList = new ListView();
            _fileList.Dock = DockStyle.Fill;
            _fileList.BorderStyle = BorderStyle.None;
            _fileList.View = View.Details;
            _fileList.FullRowSelect = true;
            _fileList.HideSelection = false;
            _fileList.MultiSelect = true;
            _fileList.ShowItemToolTips = true;
            _fileList.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            _fileList.BackColor = Theme.Surface;
            _fileList.ForeColor = Theme.Text;
            _fileList.Font = new Font("Microsoft YaHei UI", 9.1f, FontStyle.Regular, GraphicsUnit.Point);
            _nameColumn = new ColumnHeader();
            _nameColumn.Text = "文件名";
            _nameColumn.Width = 390;
            _sizeColumn = new ColumnHeader();
            _sizeColumn.Text = "大小";
            _sizeColumn.Width = 85;
            _sizeColumn.TextAlign = HorizontalAlignment.Right;
            _statusColumn = new ColumnHeader();
            _statusColumn.Text = "状态";
            _statusColumn.Width = 300;
            _fileList.Columns.AddRange(new ColumnHeader[] { _nameColumn, _sizeColumn, _statusColumn });
            _listPanel.Controls.Add(_fileList);

            _overwriteCheck = new CheckBox();
            _overwriteCheck.AutoSize = true;
            _overwriteCheck.Text = "覆盖同名文件";
            _overwriteCheck.ForeColor = Theme.Text;
            _overwriteCheck.BackColor = Theme.Background;
            _overwriteCheck.Location = new Point(30, 519);
            _overwriteCheck.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _overwriteCheck.TabIndex = 3;
            _overwriteCheck.UseVisualStyleBackColor = false;

            _outputNote = new Label();
            _outputNote.AutoSize = true;
            _outputNote.Text = "输出位置：与原 NCM 相同的文件夹，仅替换扩展名";
            _outputNote.Font = new Font("Microsoft YaHei UI", 8.7f, FontStyle.Regular, GraphicsUnit.Point);
            _outputNote.ForeColor = Theme.Muted;
            _outputNote.BackColor = Theme.Background;
            _outputNote.Location = new Point(186, 519);
            _outputNote.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            _clearLink = new LinkLabel();
            _clearLink.AutoSize = true;
            _clearLink.Text = "清空列表";
            _clearLink.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
            _clearLink.LinkColor = Theme.Muted;
            _clearLink.ActiveLinkColor = Theme.Accent;
            _clearLink.VisitedLinkColor = Theme.Muted;
            _clearLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _clearLink.BackColor = Theme.Background;
            _clearLink.Location = new Point(606, 519);
            _clearLink.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _clearLink.TabIndex = 4;

            _openFolderLink = new LinkLabel();
            _openFolderLink.AutoSize = true;
            _openFolderLink.Text = "打开输出位置";
            _openFolderLink.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
            _openFolderLink.LinkColor = Theme.Accent;
            _openFolderLink.ActiveLinkColor = Theme.AccentDark;
            _openFolderLink.VisitedLinkColor = Theme.Accent;
            _openFolderLink.DisabledLinkColor = Color.FromArgb(174, 182, 198);
            _openFolderLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _openFolderLink.BackColor = Theme.Background;
            _openFolderLink.Location = new Point(710, 519);
            _openFolderLink.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _openFolderLink.Enabled = false;
            _openFolderLink.TabIndex = 5;

            _progress = new SlimProgressBar();
            _progress.Location = new Point(28, 552);
            _progress.Size = new Size(824, 8);
            _progress.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _statusLabel = new Label();
            _statusLabel.AutoSize = false;
            _statusLabel.AutoEllipsis = true;
            _statusLabel.Text = "拖入 NCM 文件后，点击“开始转换”。";
            _statusLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            _statusLabel.ForeColor = Theme.Muted;
            _statusLabel.BackColor = Theme.Background;
            _statusLabel.Location = new Point(28, 566);
            _statusLabel.Size = new Size(550, 24);
            _statusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            _cancelButton = new RoundedButton();
            _cancelButton.Text = "停止";
            _cancelButton.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
            _cancelButton.Location = new Point(558, 604);
            _cancelButton.Size = new Size(100, 44);
            _cancelButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _cancelButton.NormalBack = Theme.Soft;
            _cancelButton.HoverBack = Color.FromArgb(226, 234, 248);
            _cancelButton.PressedBack = Color.FromArgb(214, 224, 241);
            _cancelButton.DisabledBack = Color.FromArgb(238, 241, 247);
            _cancelButton.NormalFore = Color.FromArgb(63, 77, 104);
            _cancelButton.DisabledFore = Color.FromArgb(174, 182, 198);
            _cancelButton.BorderColor = Theme.Border;
            _cancelButton.Enabled = false;
            _cancelButton.TabIndex = 6;

            _startButton = new RoundedButton();
            _startButton.Text = "开始转换";
            _startButton.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
            _startButton.Location = new Point(672, 604);
            _startButton.Size = new Size(180, 44);
            _startButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _startButton.TabIndex = 7;

            Controls.Add(_logo);
            Controls.Add(_titleLabel);
            Controls.Add(_subtitleLabel);
            Controls.Add(_localBadge);
            Controls.Add(_modeLabel);
            Controls.Add(_modePanel);
            Controls.Add(_hintLabel);
            Controls.Add(_dropZone);
            Controls.Add(_listPanel);
            Controls.Add(_overwriteCheck);
            Controls.Add(_outputNote);
            Controls.Add(_clearLink);
            Controls.Add(_openFolderLink);
            Controls.Add(_progress);
            Controls.Add(_statusLabel);
            Controls.Add(_cancelButton);
            Controls.Add(_startButton);
            AcceptButton = _startButton;
        }

        private void WireEvents()
        {
            Load += delegate
            {
                if (_initialPaths.Length > 0) AddPaths(_initialPaths);
                else SetStatus(DefaultStatus(), Theme.Muted);
                AdjustListColumns();
            };
            FormClosing += OnFormClosingEvent;
            FormClosed += delegate
            {
                if (_windowIcon != null) _windowIcon.Dispose();
            };
            _dropZone.Click += delegate { BrowseFiles(); };
            _startButton.Click += delegate { StartConversion(); };
            _cancelButton.Click += delegate { RequestCancel(); };
            _clearLink.LinkClicked += delegate { ClearList(); };
            _openFolderLink.LinkClicked += delegate { OpenOutputLocation(); };
            _fileList.Resize += delegate { AdjustListColumns(); };
            _listPanel.Paint += delegate(object sender, PaintEventArgs pe)
            {
                using (Pen pen = new Pen(Theme.Border, 1f))
                    pe.Graphics.DrawRectangle(pen, 0, 0, _listPanel.Width - 1, _listPanel.Height - 1);
            };
        }

        private void EnableDropTargets(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += FileDragEnter;
            control.DragOver += FileDragOver;
            control.DragDrop += FileDragDrop;
            control.DragLeave += FileDragLeave;
            foreach (Control child in control.Controls) EnableDropTargets(child);
        }

        private void FileDragEnter(object sender, DragEventArgs e)
        {
            if (_running || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            e.Effect = DragDropEffects.Copy;
            _dropZone.Hot = true;
            SetStatus("松开鼠标，添加 NCM 文件。", Theme.Accent);
        }

        private void FileDragOver(object sender, DragEventArgs e)
        {
            e.Effect = (!_running && e.Data.GetDataPresent(DataFormats.FileDrop)) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void FileDragDrop(object sender, DragEventArgs e)
        {
            _dropZone.Hot = false;
            if (_running || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null) AddPaths(paths);
        }

        private void FileDragLeave(object sender, EventArgs e)
        {
            Point cursor = PointToClient(Cursor.Position);
            if (!ClientRectangle.Contains(cursor))
            {
                _dropZone.Hot = false;
                if (!_running) SetStatus(DefaultStatus(), Theme.Muted);
            }
        }

        private void BrowseFiles()
        {
            if (_running) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择 NCM 音频文件";
                dialog.Filter = "NCM 音频 (*.ncm)|*.ncm|所有文件 (*.*)|*.*";
                dialog.Multiselect = true;
                dialog.CheckFileExists = true;
                dialog.RestoreDirectory = true;
                if (dialog.ShowDialog(this) == DialogResult.OK) AddPaths(dialog.FileNames);
            }
        }

        private void AddPaths(IEnumerable<string> paths)
        {
            if (_running || paths == null) return;
            int ignoredCount;
            List<string> expanded = InputCollector.Expand(paths, out ignoredCount);
            int added = 0;
            for (int i = 0; i < expanded.Count; i++)
            {
                string path = expanded[i];
                if (IndexOfFile(path) >= 0) continue;

                _files.Add(path);
                _rowStates.Add(RowState.Pending);
                ListViewItem item = new ListViewItem(Path.GetFileName(path));
                item.UseItemStyleForSubItems = false;
                item.ToolTipText = path;
                ListViewItem.ListViewSubItem sizeSub = new ListViewItem.ListViewSubItem(item, FormatSize(new FileInfo(path).Length));
                sizeSub.ForeColor = Theme.Muted;
                ListViewItem.ListViewSubItem statusSub = new ListViewItem.ListViewSubItem(item, "等待转换");
                statusSub.ForeColor = Theme.Muted;
                item.SubItems.Add(sizeSub);
                item.SubItems.Add(statusSub);
                _fileList.Items.Add(item);
                added++;
            }

            if (added > 0)
            {
                if (_fileList.Items.Count > 0) _fileList.EnsureVisible(_fileList.Items.Count - 1);
                string extra = ignoredCount > 0 ? "，忽略 " + ignoredCount + " 个非 NCM 项目" : String.Empty;
                SetStatus("已添加 " + added + " 个文件，列表共 " + _files.Count + " 个" + extra + "。", Theme.Accent);
            }
            else if (ignoredCount > 0)
            {
                SetStatus("没有添加文件：请拖入 .ncm 文件，或包含 NCM 文件的文件夹。", Theme.Warning);
            }
            else if (expanded.Count == 0)
            {
                SetStatus("所选文件夹中没有找到 .ncm 文件。", Theme.Warning);
            }
            else
            {
                SetStatus("这些 NCM 文件已经在列表中。", Theme.Muted);
            }
        }

        private int IndexOfFile(string path)
        {
            for (int i = 0; i < _files.Count; i++)
            {
                if (String.Equals(_files[i], path, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        private void ClearList()
        {
            if (_running) return;
            _files.Clear();
            _rowStates.Clear();
            _fileList.Items.Clear();
            _progress.Value = 0;
            SetStatus(DefaultStatus(), Theme.Muted);
        }

        private string DefaultStatus()
        {
            if (_files.Count == 0) return "拖入 NCM 文件后，点击“开始转换”。";
            return "已添加 " + _files.Count + " 个文件，点击“开始转换”。";
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024L * 1024L) return (bytes / 1024.0).ToString("0.#") + " KB";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
            return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
        }

        private void AdjustListColumns()
        {
            if (_fileList == null || _fileList.Columns.Count < 3) return;
            int width = Math.Max(420, _fileList.ClientSize.Width - 4);
            int sizeWidth = 86;
            int statusWidth = Math.Min(300, Math.Max(190, width / 4));
            int nameWidth = Math.Max(190, width - sizeWidth - statusWidth - 22);
            _nameColumn.Width = nameWidth;
            _sizeColumn.Width = sizeWidth;
            _statusColumn.Width = statusWidth;
        }

        private void SetStatus(string text, Color color)
        {
            _statusLabel.Text = text ?? String.Empty;
            _statusLabel.ForeColor = color;
        }

        private void OnFormClosingEvent(object sender, FormClosingEventArgs e)
        {
            if (_running)
            {
                e.Cancel = true;
                MessageBox.Show(this, "正在转换，请先点击“停止”，等待当前任务结束后再关闭窗口。", "NCM 音频转换器",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OpenOutputLocation()
        {
            if (String.IsNullOrEmpty(_lastOutputPath)) return;
            try
            {
                if (File.Exists(_lastOutputPath))
                {
                    ProcessStartInfo info = new ProcessStartInfo();
                    info.FileName = "explorer.exe";
                    info.Arguments = "/select,\"" + _lastOutputPath + "\"";
                    info.UseShellExecute = true;
                    Process.Start(info);
                }
                else
                {
                    string dir = Path.GetDirectoryName(_lastOutputPath);
                    if (!String.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        ProcessStartInfo info = new ProcessStartInfo();
                        info.FileName = "explorer.exe";
                        info.Arguments = "\"" + dir + "\"";
                        info.UseShellExecute = true;
                        Process.Start(info);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开输出位置：" + ex.Message, "NCM 音频转换器",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void StartConversion()
        {
            if (_running) return;
            if (_files.Count == 0)
            {
                MessageBox.Show(this, "请先把 .ncm 文件拖到窗口中，或点击虚线框选择文件。", "NCM 音频转换器",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<ConversionJob> jobs = new List<ConversionJob>();
            for (int i = 0; i < _files.Count; i++)
            {
                string directory = Path.GetDirectoryName(_files[i]);
                if (String.IsNullOrEmpty(directory)) directory = Environment.CurrentDirectory;
                ConversionJob job = new ConversionJob();
                job.Index = i;
                job.InputPath = _files[i];
                job.OutputDirectory = directory;
                job.AsWav = _wavMode.Checked;
                job.Overwrite = _overwriteCheck.Checked;
                job.DisplayName = Path.GetFileName(_files[i]);
                jobs.Add(job);
                SetRowVisual(i, RowState.Pending, "等待转换", Theme.Muted, null);
            }

            _running = true;
            _cancelRequested = false;
            _lastOutputPath = null;
            _service.ResetCancellation();
            _progress.Value = 0;
            _cancelButton.Text = "停止";
            ApplyBusyState();
            SetStatus("正在准备音频转码组件…", Theme.Accent);

            _worker = new BackgroundWorker();
            _worker.WorkerReportsProgress = true;
            _worker.WorkerSupportsCancellation = true;
            _worker.DoWork += Worker_DoWork;
            _worker.ProgressChanged += Worker_ProgressChanged;
            _worker.RunWorkerCompleted += Worker_RunWorkerCompleted;
            _worker.RunWorkerAsync(jobs);
        }

        private void ApplyBusyState()
        {
            bool idle = !_running;
            _mp3Mode.Enabled = idle;
            _wavMode.Enabled = idle;
            _overwriteCheck.Enabled = idle;
            _startButton.Enabled = idle;
            _clearLink.Enabled = idle;
            _cancelButton.Enabled = _running;
            _openFolderLink.Enabled = idle && !String.IsNullOrEmpty(_lastOutputPath);
            if (idle) _cancelButton.Text = "停止";
        }

        private void RequestCancel()
        {
            if (!_running) return;
            _cancelRequested = true;
            _cancelButton.Enabled = false;
            _cancelButton.Text = "正在停止";
            SetStatus("正在停止转换，请稍候…", Theme.Muted);
            _service.Cancel();
        }

        private void Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            BackgroundWorker worker = (BackgroundWorker)sender;
            List<ConversionJob> jobs = (List<ConversionJob>)e.Argument;

            try
            {
                _service.PrepareFfmpeg();
            }
            catch (Exception ex)
            {
                string message = ex.Message;
                for (int i = 0; i < jobs.Count; i++)
                {
                    ConversionJob failedJob = jobs[i];
                    int percent = (int)Math.Round((failedJob.Index + 1) * 100.0 / jobs.Count);
                    ReportRow(worker, jobs, failedJob, RowState.Failed, "失败：" + message, percent, message, null,
                        "无法启动转换组件：" + message);
                }
                return;
            }

            for (int i = 0; i < jobs.Count; i++)
            {
                ConversionJob job = jobs[i];
                if (worker.CancellationPending || _cancelRequested || _service.IsCancellationRequested)
                {
                    e.Cancel = true;
                    return;
                }

                int startPercent = (int)(job.Index * 100.0 / jobs.Count);
                ReportRow(worker, jobs, job, RowState.Working, "正在读取 NCM 文件头", startPercent,
                    "正在读取 NCM 文件头", null, "正在处理 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName);

                try
                {
                    ConversionOutcome outcome = _service.Convert(
                        job.InputPath,
                        job.OutputDirectory,
                        job.AsWav,
                        job.Overwrite,
                        delegate(int filePercent, string message)
                        {
                            if (_cancelRequested) return;
                            int overall = (int)Math.Floor((job.Index * 100.0 + Math.Min(96, filePercent) * 0.94) / jobs.Count);
                            ProgressMessage update = new ProgressMessage();
                            update.Index = job.Index;
                            update.State = RowState.Working;
                            update.RowText = message;
                            update.Tooltip = "当前步骤：" + message;
                            update.Headline = "正在处理 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName + " · " + message;
                            ReportProgressSafe(worker, overall, update);
                        });

                    int donePercent = (int)Math.Round((job.Index + 1) * 100.0 / jobs.Count);
                    string headlineBase = "已完成 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName;
                    if (outcome.Status == ConversionStatus.Done)
                    {
                        string rowText = "完成 · " + Path.GetFileName(outcome.OutputPath);
                        ReportRow(worker, jobs, job, RowState.Done, rowText, donePercent,
                            "已输出：\r\n" + outcome.OutputPath, outcome.OutputPath, headlineBase);
                    }
                    else if (outcome.Status == ConversionStatus.Skipped)
                    {
                        ReportRow(worker, jobs, job, RowState.Skipped, "已跳过（同名文件已存在）", donePercent,
                            outcome.Message + "\r\n" + outcome.OutputPath, outcome.OutputPath,
                            "已跳过 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName);
                    }
                    else
                    {
                        ReportRow(worker, jobs, job, RowState.Failed, "失败：" + outcome.Message, donePercent,
                            outcome.Message, null, "转换失败 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName);
                    }
                }
                catch (OperationCanceledException)
                {
                    ReportRow(worker, jobs, job, RowState.Cancelled, "已取消", (int)((job.Index + 0.5) * 100.0 / jobs.Count),
                        "已取消", null, "已停止当前转换");
                    e.Cancel = true;
                    return;
                }
                catch (Exception ex)
                {
                    int failedPercent = (int)Math.Round((job.Index + 1) * 100.0 / jobs.Count);
                    ReportRow(worker, jobs, job, RowState.Failed, "失败：" + ex.Message, failedPercent,
                        ex.Message, null, "转换失败 " + (job.Index + 1) + " / " + jobs.Count + " · " + job.DisplayName);
                }

                if (worker.CancellationPending || _cancelRequested || _service.IsCancellationRequested)
                {
                    e.Cancel = true;
                    return;
                }
            }
        }

        private static void ReportRow(
            BackgroundWorker worker,
            List<ConversionJob> jobs,
            ConversionJob job,
            RowState state,
            string rowText,
            int percent,
            string tooltip,
            string outputPath,
            string headline)
        {
            ProgressMessage message = new ProgressMessage();
            message.Index = job.Index;
            message.State = state;
            message.RowText = rowText;
            message.Tooltip = tooltip;
            message.OutputPath = outputPath;
            message.Headline = headline;
            ReportProgressSafe(worker, percent, message);
        }

        private static void ReportProgressSafe(BackgroundWorker worker, int percent, object state)
        {
            try
            {
                if (worker != null && worker.IsBusy)
                    worker.ReportProgress(Math.Max(0, Math.Min(100, percent)), state);
            }
            catch (InvalidOperationException) { }
        }

        private void Worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            if (!_running) return;
            _progress.Value = Math.Max(0, Math.Min(100, e.ProgressPercentage));
            ProgressMessage message = e.UserState as ProgressMessage;
            if (message == null) return;

            Color color = StateColor(message.State);
            SetStatus(message.Headline, color);
            UpdateRow(message);
        }

        private void UpdateRow(ProgressMessage message)
        {
            if (message.Index < 0 || message.Index >= _files.Count) return;
            if (!String.IsNullOrEmpty(message.OutputPath)) _lastOutputPath = message.OutputPath;
            SetRowVisual(message.Index, message.State, message.RowText, StateColor(message.State), message.Tooltip);
        }

        private void SetRowVisual(int index, RowState state, string text, Color color, string tooltip)
        {
            if (index < 0 || index >= _rowStates.Count || index >= _fileList.Items.Count) return;
            _rowStates[index] = state;
            ListViewItem item = _fileList.Items[index];
            item.SubItems[2].Text = text ?? String.Empty;
            item.SubItems[2].ForeColor = color;
            string tip = _files[index];
            if (!String.IsNullOrEmpty(tooltip)) tip += "\r\n" + tooltip;
            item.ToolTipText = tip;
        }

        private static Color StateColor(RowState state)
        {
            if (state == RowState.Done) return Theme.Success;
            if (state == RowState.Failed) return Theme.Danger;
            if (state == RowState.Skipped) return Theme.Warning;
            if (state == RowState.Working) return Theme.Accent;
            return Theme.Muted;
        }

        private void Worker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            BackgroundWorker worker = (BackgroundWorker)sender;
            _running = false;

            if (_cancelRequested || e.Cancelled)
            {
                for (int i = 0; i < _rowStates.Count; i++)
                {
                    if (_rowStates[i] == RowState.Pending || _rowStates[i] == RowState.Working)
                        SetRowVisual(i, RowState.Cancelled, "已取消", Theme.Muted, "已取消");
                }
                ApplyBusyState();
                SetStatus("已停止转换，已经完成的文件已保留。", Theme.Muted);
                if (_worker == worker) { _worker.Dispose(); _worker = null; }
                return;
            }

            if (e.Error != null)
            {
                string message = "转换过程出现未预期错误：" + e.Error.Message;
                for (int i = 0; i < _rowStates.Count; i++)
                {
                    if (_rowStates[i] == RowState.Pending || _rowStates[i] == RowState.Working)
                        SetRowVisual(i, RowState.Failed, "失败：" + e.Error.Message, Theme.Danger, e.Error.Message);
                }
                _progress.Value = 100;
                ApplyBusyState();
                SetStatus(message, Theme.Danger);
                if (_worker == worker) { _worker.Dispose(); _worker = null; }
                MessageBox.Show(this, message, "NCM 音频转换器", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int done = CountRows(RowState.Done);
            int skipped = CountRows(RowState.Skipped);
            int failed = CountRows(RowState.Failed);
            int pending = CountRows(RowState.Pending);
            if (pending > 0)
            {
                for (int i = 0; i < _rowStates.Count; i++)
                {
                    if (_rowStates[i] == RowState.Pending)
                        SetRowVisual(i, RowState.Cancelled, "未处理", Theme.Muted, "未处理");
                }
            }

            _progress.Value = (_files.Count > 0) ? (int)Math.Round((done + skipped + failed) * 100.0 / _files.Count) : 0;
            if (failed == 0 && skipped == 0)
            {
                _progress.Value = 100;
                SetStatus("全部完成：成功 " + done + " 个文件，输出名称与原文件名一致。", Theme.Success);
            }
            else if (failed == 0)
            {
                SetStatus("处理完成：成功 " + done + " 个，跳过 " + skipped + " 个同名文件。", Theme.Warning);
            }
            else
            {
                SetStatus("处理完成：成功 " + done + " 个，跳过 " + skipped + " 个，失败 " + failed + " 个。", Theme.Danger);
            }

            ApplyBusyState();
            if (_worker == worker) { _worker.Dispose(); _worker = null; }

            if (skipped > 0 || failed > 0)
            {
                string details = BuildOutcomeMessage(done, skipped, failed);
                MessageBox.Show(this, details, "转换结果", MessageBoxButtons.OK,
                    failed > 0 ? MessageBoxIcon.Error : MessageBoxIcon.Warning);
            }
        }

        private int CountRows(RowState state)
        {
            int count = 0;
            for (int i = 0; i < _rowStates.Count; i++)
                if (_rowStates[i] == state) count++;
            return count;
        }

        private string BuildOutcomeMessage(int done, int skipped, int failed)
        {
            StringBuilder text = new StringBuilder();
            text.AppendFormat("成功：{0} 个\r\n跳过：{1} 个\r\n失败：{2} 个", done, skipped, failed);
            if (skipped > 0)
            {
                text.Append("\r\n\r\n跳过的文件：\r\n");
                int shown = 0;
                for (int i = 0; i < _rowStates.Count && shown < 6; i++)
                {
                    if (_rowStates[i] == RowState.Skipped)
                    {
                        text.Append("· ").Append(Path.GetFileName(_files[i])).Append("（同名文件已存在）\r\n");
                        shown++;
                    }
                }
                if (shown < skipped) text.Append("· ……\r\n");
                text.Append("\r\n如需覆盖已有输出，请勾选“覆盖同名文件”后重新转换。");
            }
            if (failed > 0)
            {
                text.Append("\r\n\r\n失败明细：\r\n");
                int shown = 0;
                for (int i = 0; i < _rowStates.Count && shown < 6; i++)
                {
                    if (_rowStates[i] == RowState.Failed)
                    {
                        string reason = _fileList.Items[i].SubItems[2].Text;
                        if (reason.StartsWith("失败：")) reason = reason.Substring(3);
                        if (reason.Length > 140) reason = reason.Substring(0, 140) + "...";
                        text.Append("· ").Append(Path.GetFileName(_files[i])).Append("：").Append(reason).Append("\r\n");
                        shown++;
                    }
                }
                if (shown < failed) text.Append("· ……\r\n");
            }
            return text.ToString();
        }
    }
}








