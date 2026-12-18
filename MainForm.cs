namespace CardImageModMaker;

internal sealed class MainForm : Form
{
    private readonly Panel _root = new();
    private readonly Label _status = new();
    private List<CardRecord> _cards = [];
    private ProjectInfo? _currentProject;
    private ProjectData? _currentProjectData;
    private CardRecord? _selectedCard;
    private PictureBox? _previewBox;
    private CheckBox? _ancientCheckBox;
    private Label? _selectedCardLabel;
    private TextBox? _searchBox;
    private ListBox? _resultList;
    private bool _suppressAncientChange;
    private string? _pendingImagePath;

    internal MainForm()
    {
        Text = "卡图 Mod 制作辅助工具";
        Width = 980;
        Height = 720;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        MinimumSize = new Size(900, 660);

        _root.Dock = DockStyle.Fill;
        _root.BackColor = Color.White;
        Controls.Add(_root);

        ShowHome();
    }

    private void ShowHome()
    {
        _currentProject = null;
        _currentProjectData = null;
        _selectedCard = null;
        _pendingImagePath = null;

        _root.Controls.Clear();
        _root.Controls.Add(MakeTitle("卡图 Mod 制作辅助工具", 32));
        _root.Controls.Add(MakeDescription(
            "先点击“新建/更新卡名文件”。工具会安装 CardsReader 辅助 mod；如果提示缺少文件，请启动一次游戏生成卡牌信息后再点一次。",
            72,
            860));
        StateStore.SyncProjects();
        var updateButton = MakeButton("新建/更新卡名文件", 150, UpdateCardIdsClicked);
        var newButton = MakeButton("新建项目", 212, NewProjectClicked);
        var enterButton = MakeButton("进入项目", 274, EnterProjectClicked);
        var exitButton = MakeButton("退出", 336, (_, _) => Close());

        _root.Controls.Add(updateButton);
        _root.Controls.Add(newButton);
        _root.Controls.Add(enterButton);
        _root.Controls.Add(exitButton);

        SetupStatus("准备就绪。", 420);
    }

    private void ShowProject(ProjectInfo project)
    {
        _currentProject = project;
        _currentProjectData = StateStore.LoadProject(project);
        _cards = CardCatalogService.LoadCards();
        _selectedCard = null;
        _pendingImagePath = null;

        _root.Controls.Clear();
        _root.Controls.Add(MakeTitle($"项目：{project.Name}", 24));

        var renameButton = MakeSmallButton("修改项目名", 30, 76, RenameProjectClicked);
        var exportButton = MakeSmallButton("导出项目包", 180, 76, ExportProjectClicked);
        var backButton = MakeSmallButton("返回首页", 330, 76, (_, _) => ShowHome());
        _root.Controls.Add(renameButton);
        _root.Controls.Add(exportButton);
        _root.Controls.Add(backButton);

        _root.Controls.Add(MakeSectionTitle("加入卡图/更新卡图", 132, 760));

        _searchBox = new TextBox
        {
            Left = 30,
            Top = 174,
            Width = 390,
            Height = 28,
            PlaceholderText = "输入中文名、CARD.ID 或详细 ID 搜索",
            BorderStyle = BorderStyle.FixedSingle,
        };
        _searchBox.TextChanged += (_, _) => UpdateSearchResults();

        _resultList = new ListBox
        {
            Left = 30,
            Top = 212,
            Width = 390,
            Height = 330,
            BorderStyle = BorderStyle.FixedSingle,
        };
        _resultList.SelectedIndexChanged += (_, _) => CardSelected();

        _selectedCardLabel = new Label
        {
            Left = 450,
            Top = 174,
            Width = 460,
            Height = 82,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(6),
            Text = "尚未选择卡牌。",
        };

        _previewBox = new PictureBox
        {
            Left = 450,
            Top = 272,
            Width = 240,
            Height = 330,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White,
            SizeMode = PictureBoxSizeMode.Zoom,
        };

        var insertButton = MakeSmallButton("选择图片", 720, 272, InsertImageClicked);
        var confirmButton = MakeSmallButton("确认修改", 720, 324, ConfirmImageChangeClicked);
        var removeButton = MakeSmallButton("移出当前卡图", 720, 376, RemoveCardImageClicked);
        _ancientCheckBox = new CheckBox
        {
            Left = 720,
            Top = 428,
            Width = 180,
            Height = 32,
            Text = "先古卡样式",
            BackColor = Color.White,
            Checked = false,
        };
        _ancientCheckBox.CheckedChanged += (_, _) => AncientSettingChanged();

        _root.Controls.Add(_searchBox);
        _root.Controls.Add(_resultList);
        _root.Controls.Add(_selectedCardLabel);
        _root.Controls.Add(_previewBox);
        _root.Controls.Add(insertButton);
        _root.Controls.Add(confirmButton);
        _root.Controls.Add(removeButton);
        _root.Controls.Add(_ancientCheckBox);

        SetupStatus(
            _cards.Count == 0
                ? "未读取到卡名文件。请返回首页，点击“新建/更新卡名文件”。"
                : $"已读取 {_cards.Count} 个卡图条目。输入内容开始搜索。",
            620);
    }

    private void UpdateCardIdsClicked(object? sender, EventArgs e)
    {
        try
        {
            if (CardCatalogService.UpdateLocalCardIds(out var message))
            {
                _cards = CardCatalogService.LoadCards();
                ShowInfo(message);
                SetStatus(message);
            }
            else
            {
                ShowWarning(message);
                SetStatus(message);
            }
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            SetStatus("更新卡名文件失败。");
        }
    }

    private void NewProjectClicked(object? sender, EventArgs e)
    {
        var name = PromptDialog.Show(this, "新建项目", "项目名只能包含英文、数字和下划线：");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        try
        {
            var project = ProjectService.CreateProject(name);
            ShowInfo($"项目创建成功：{project.Name}");
            ShowProject(project);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void EnterProjectClicked(object? sender, EventArgs e)
    {
        var state = StateStore.LoadState();
        if (state.Projects.Count == 0)
        {
            ShowWarning("还没有项目，请先新建项目。");
            return;
        }

        using var dialog = new Form
        {
            Text = "进入项目",
            ClientSize = new Size(420, 170),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.White,
        };

        var combo = new ComboBox
        {
            Left = 20,
            Top = 24,
            Width = 360,
            DropDownStyle = ComboBoxStyle.DropDownList,
            DataSource = state.Projects.OrderBy(project => project.Name).ToList(),
            DisplayMember = nameof(ProjectInfo.Name),
        };

        var okButton = new Button
        {
            Text = "进入",
            Left = 210,
            Top = 82,
            Width = 80,
            Height = 34,
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
        };
        var cancelButton = new Button
        {
            Text = "取消",
            Left = 300,
            Top = 82,
            Width = 80,
            Height = 34,
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
        };

        dialog.Controls.Add(combo);
        dialog.Controls.Add(okButton);
        dialog.Controls.Add(cancelButton);
        dialog.AcceptButton = okButton;
        dialog.CancelButton = cancelButton;

        if (dialog.ShowDialog(this) == DialogResult.OK && combo.SelectedItem is ProjectInfo project)
        {
            ShowProject(project);
        }
    }

    private void RenameProjectClicked(object? sender, EventArgs e)
    {
        if (_currentProject is null)
        {
            return;
        }

        var newName = PromptDialog.Show(this, "修改项目名", "项目名只能包含英文、数字和下划线：", _currentProject.Name);
        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        try
        {
            _currentProject = ProjectService.RenameProject(_currentProject, newName);
            ShowInfo("项目名修改成功。");
            ShowProject(_currentProject);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void ExportProjectClicked(object? sender, EventArgs e)
    {
        if (_currentProject is null || _currentProjectData is null)
        {
            return;
        }

        try
        {
            var result = ProjectService.ExportProjectDirect(_currentProject, _currentProjectData);
            var hasAncient = _currentProjectData.Cards.Any(c => c.AncientStyle);
            var ancientNote = hasAncient
                ? "\n包含先古卡样式。"
                : "";
            var message = $"导出成功。\n\n解压到游戏 Mods 目录并替换旧包，重启游戏后生效。{ancientNote}\n\n目录：{result.PackageDirectory}\n压缩包：{result.ZipPath}";
            ShowInfo(message);
            SetStatus($"导出成功：{result.ZipPath}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            SetStatus("导出失败。");
        }
    }

    private void UpdateSearchResults()
    {
        if (_searchBox is null || _resultList is null)
        {
            return;
        }

        var results = CardCatalogService.Search(_cards, _searchBox.Text);
        _resultList.BeginUpdate();
        _resultList.DataSource = null;
        _resultList.DataSource = results;
        _resultList.DisplayMember = nameof(CardRecord.Title);
        _resultList.EndUpdate();
    }

    private void CardSelected()
    {
        if (_resultList?.SelectedItem is not CardRecord card ||
            _currentProject is null ||
            _currentProjectData is null)
        {
            _selectedCard = null;
            _pendingImagePath = null;
            _selectedCardLabel!.Text = "尚未选择卡牌。";
            LoadPreview(null);
            return;
        }

        _selectedCard = card;
        _pendingImagePath = null;
        _selectedCardLabel!.Text = $"{card.Title}\n{card.CardId}\n{card.ModelType}";

        var entry = ProjectService.FindEntry(_currentProjectData, card);
        if (_ancientCheckBox is not null)
        {
            _suppressAncientChange = true;
            _ancientCheckBox.Checked = entry?.AncientStyle ?? false;
            _suppressAncientChange = false;
        }

        LoadPreview(entry);
        SetStatus(entry is null ? "已选择卡牌。请选择图片后点击“确认修改”。" : "已选择卡牌。可选择新图片或修改先古设置后点击“确认修改”。");
    }

    private void InsertImageClicked(object? sender, EventArgs e)
    {
        if (_currentProject is null || _currentProjectData is null || _selectedCard is null)
        {
            ShowWarning("请先搜索并选择一张卡。");
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "选择卡图",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.webp",
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            ProjectService.ValidateImagePath(dialog.FileName);
            _pendingImagePath = dialog.FileName;
            LoadPreviewFromPath(dialog.FileName);
            SetStatus($"已选择图片，尚未保存。确认无误后点击“确认修改”：{Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private void ConfirmImageChangeClicked(object? sender, EventArgs e)
    {
        if (_currentProject is null || _currentProjectData is null || _selectedCard is null)
        {
            ShowWarning("请先搜索并选择一张卡。");
            return;
        }

        try
        {
            var ancientStyle = _ancientCheckBox?.Checked ?? false;
            ProjectCardEntry? entry;
            if (!string.IsNullOrWhiteSpace(_pendingImagePath))
            {
                entry = ProjectService.AddOrUpdateCardImage(
                    _currentProject,
                    _currentProjectData,
                    _selectedCard,
                    _pendingImagePath,
                    ancientStyle);
            }
            else
            {
                entry = ProjectService.FindEntry(_currentProjectData, _selectedCard);
                if (entry is null)
                {
                    ShowWarning("还没有为这张卡选择图片。请先点击“选择图片”。");
                    return;
                }

                ProjectService.SetAncientStyle(_currentProject, _currentProjectData, _selectedCard, ancientStyle);
                entry.AncientStyle = ancientStyle;
            }

            _pendingImagePath = null;
            LoadPreview(entry);
            ShowInfo("修改已确认。");
            SetStatus($"已保存：{_selectedCard.Title}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            SetStatus("保存失败。");
        }
    }

    private void RemoveCardImageClicked(object? sender, EventArgs e)
    {
        if (_currentProject is null || _currentProjectData is null || _selectedCard is null)
        {
            ShowWarning("请先搜索并选择一张卡。");
            return;
        }

        if (ProjectService.FindEntry(_currentProjectData, _selectedCard) is null)
        {
            ShowWarning("这张卡当前没有已替换的卡图。");
            return;
        }

        var result = MessageBox.Show(
            this,
            $"确定移出“{_selectedCard.Title}”当前替换的卡图吗？\n项目中保存的对应图片也会删除。",
            "移出当前卡图",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (result != DialogResult.Yes)
        {
            return;
        }

        try
        {
            if (!ProjectService.RemoveCardImage(_currentProject, _currentProjectData, _selectedCard))
            {
                ShowWarning("这张卡当前没有已替换的卡图。");
                return;
            }

            _pendingImagePath = null;
            if (_ancientCheckBox is not null)
            {
                _suppressAncientChange = true;
                _ancientCheckBox.Checked = false;
                _suppressAncientChange = false;
            }

            LoadPreview(null);
            ShowInfo("已移出当前替换卡图。重新导出项目后，游戏会恢复使用其他可用卡图。");
            SetStatus($"已移出：{_selectedCard.Title}");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            SetStatus("移出卡图失败。");
        }
    }

    private void AncientSettingChanged()
    {
        if (_currentProject is null ||
            _currentProjectData is null ||
            _selectedCard is null ||
            _ancientCheckBox is null ||
            _suppressAncientChange)
        {
            return;
        }

        SetStatus(_ancientCheckBox.Checked ? "先古卡样式待确认。请点击“确认修改”保存。" : "普通卡样式待确认。请点击“确认修改”保存。");
    }

    private void LoadPreview(ProjectCardEntry? entry)
    {
        if (_previewBox is null || _currentProject is null)
        {
            return;
        }

        var oldImage = _previewBox.Image;
        _previewBox.Image = null;
        oldImage?.Dispose();

        if (entry is null)
        {
            return;
        }

        var imagePath = ProjectService.GetImagePath(_currentProject, entry);
        if (!File.Exists(imagePath))
        {
            return;
        }

        LoadPreviewFromPath(imagePath);
    }

    private void LoadPreviewFromPath(string imagePath)
    {
        if (_previewBox is null)
        {
            return;
        }

        var oldImage = _previewBox.Image;
        _previewBox.Image = null;
        oldImage?.Dispose();

        try
        {
            using var stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var image = Image.FromStream(stream);
            _previewBox.Image = new Bitmap(image);
        }
        catch
        {
            _previewBox.Image = null;
            SetStatus("该图片无法预览，但仍会被打包。");
        }
    }

    private Label MakeTitle(string text, int top)
    {
        return new Label
        {
            Text = text,
            Left = 30,
            Top = top,
            Width = 900,
            Height = 42,
            Font = new Font(Font.FontFamily, 16, FontStyle.Regular),
            BackColor = Color.White,
        };
    }

    private Label MakeDescription(string text, int top, int width)
    {
        return new Label
        {
            Text = text,
            Left = 30,
            Top = top,
            Width = width,
            Height = 64,
            BackColor = Color.White,
        };
    }

    private Label MakeSectionTitle(string text, int top, int width)
    {
        return new Label
        {
            Text = text,
            Left = 30,
            Top = top,
            Width = width,
            Height = 30,
            Font = new Font(Font.FontFamily, 11, FontStyle.Regular),
            BackColor = Color.White,
        };
    }

    private Button MakeButton(string text, int top, EventHandler handler)
    {
        var button = new Button
        {
            Text = text,
            Left = 30,
            Top = top,
            Width = 320,
            Height = 48,
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        button.Click += handler;
        return button;
    }

    private Button MakeSmallButton(string text, int left, int top, EventHandler handler)
    {
        var button = new Button
        {
            Text = text,
            Left = left,
            Top = top,
            Width = 130,
            Height = 40,
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat,
        };
        button.Click += handler;
        return button;
    }

    private void SetupStatus(string text, int top)
    {
        _status.Text = text;
        _status.Left = 30;
        _status.Top = top;
        _status.Width = 900;
        _status.Height = 72;
        _status.BackColor = Color.White;
        _status.BorderStyle = BorderStyle.FixedSingle;
        _status.Padding = new Padding(8);
        if (!_root.Controls.Contains(_status))
        {
            _root.Controls.Add(_status);
        }
    }

    private void SetStatus(string text)
    {
        _status.Text = text;
    }

    private void ShowInfo(string message)
    {
        MessageBox.Show(this, message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowWarning(string message)
    {
        MessageBox.Show(this, message, "警告", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void ShowError(string message)
    {
        MessageBox.Show(this, message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
