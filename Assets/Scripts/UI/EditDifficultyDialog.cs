using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenLeap
{
    /// <summary>v46: "编辑该谱面" now asks whether to edit the current difficulty or create a sibling difficulty.</summary>
    public partial class GameUi
    {
        private bool _editChartPromptOpen;
        private ChartData _editPromptChart;
        private InputField _newDifficultyNameField, _newDifficultyValueField;
        private Text _newDifficultyError, _newDifficultyPreview;
        public bool IsEditChartPromptOpen => _editChartPromptOpen;

        public void ShowEditChartPrompt(ChartData chart)
        {
            if (chart == null) return;
            ClearOverlay();
            _editChartPromptOpen = true;
            _editPromptChart = chart;
            Color accent = DifficultyColor(chart);
            var root = UiKit.Stretch(_overlayRoot, "EditChartPromptOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            var dimImg = UiKit.AddImage(dim, new Color(0.003f, 0.006f, 0.026f, 0.88f), false, true);
            var dimBtn = dim.gameObject.AddComponent<Button>();
            dimBtn.targetGraphic = dimImg; dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(CloseEditChartPrompt);
            var panel = UiKit.Center(root, "EditChartPromptPanel", 0, 0, 1000, 560);
            UiKit.Round(panel, new Color(0.045f, 0.069f, 0.165f, 0.998f), true);
            UiKit.AddOutline(panel, new Color(accent.r, accent.g, accent.b, 0.85f));
            var bar = UiKit.TL(panel, "Accent", 32, 34, 6, 62);
            UiKit.Round(bar, accent, false);
            UiKit.LabelTL(panel, "Title", "编辑该谱面", 58, 24, 600, 54, 40, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "选择要修改当前难度，还是以它为模板创建一个新的难度。", 60, 82, 850, 28, 20, Palette.Muted);
            UiKit.LabelTL(panel, "SongInfo", "《" + chart.title + "》  ·  当前  " + chart.difficulty + "  " + chart.difficultyValue.ToString("0.0"),
                60, 118, 850, 28, 21, accent, TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);

            var currentBtn = UiKit.MakeButtonCustom(panel, "EditCurrentDifficultyButton", "", 0, 1, 0, 1, 32, -172, 444, 230,
                () => _app.EditCurrentDifficultyFromSongSelect(), new Color(0.065f, 0.098f, 0.225f, 0.99f), accent, Palette.Text, 20);
            UiKit.LabelTL(currentBtn.transform, "ChoiceTitle", "编辑当前难度", 26, 24, 392, 54, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(currentBtn.transform, "ChoiceDiff", chart.difficulty + "  ·  " + chart.difficultyValue.ToString("0.0"), 26, 86, 392, 34, 24, accent,
                TextAnchor.MiddleLeft, FontStyle.Bold, false, ArtLib.FontNum);
            UiKit.LabelTL(currentBtn.transform, "ChoiceDesc", "直接打开现有谱面进行修改。\n保留曲目、音频、曲绘与已有成绩。", 26, 132, 392, 76, 19, Palette.Muted,
                TextAnchor.UpperLeft, FontStyle.Normal, true);

            var createBtn = UiKit.MakeButtonCustom(panel, "CreateNewDifficultyButton", "", 0, 1, 0, 1, 504, -172, 444, 230,
                ShowNewDifficultyForm, new Color(0.07f, 0.085f, 0.18f, 0.99f), Palette.Gold, Palette.Text, 20);
            UiKit.LabelTL(createBtn.transform, "ChoiceTitle", "＋  创建新难度", 26, 24, 392, 54, 34, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(createBtn.transform, "ChoiceDiff", "同一首曲目下的新难度", 26, 86, 392, 34, 24, Palette.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(createBtn.transform, "ChoiceDesc", "复制当前谱面内容，另存为一个新难度。\n创建后直接进入制谱器继续调整。", 26, 132, 392, 76, 19, Palette.Muted,
                TextAnchor.UpperLeft, FontStyle.Normal, true);

            UiKit.MakeButton(panel, "CancelEditPromptButton", "取消  (Esc)", 0, 1, 0, 1, 372, -446, 256, 54, CloseEditChartPrompt, BtnStyle.Ghost, 22);
            UiKit.LabelTL(panel, "PromptHint", "创建新难度不会修改原来的难度、音频或曲绘。", 34, 516, 932, 24, 15, Palette.Dim, TextAnchor.MiddleCenter);
        }

        public void CloseEditChartPrompt()
        {
            _editChartPromptOpen = false;
            _editPromptChart = null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            ClearOverlay();
        }

        private string SuggestNewDifficultyName(ChartData chart)
        {
            var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string gid = string.IsNullOrEmpty(chart.songId) ? chart.id : chart.songId;
            var all = SaveSystem.LoadAllCharts();
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i]; if (c == null) continue;
                string g = string.IsNullOrEmpty(c.songId) ? c.id : c.songId;
                if (g == gid) names.Add(c.difficulty ?? "");
            }
            string baseName = "新难度";
            if (!names.Contains(baseName)) return baseName;
            for (int n = 2; n < 100; n++) if (!names.Contains(baseName + " " + n)) return baseName + " " + n;
            return baseName;
        }

        public void ShowNewDifficultyForm()
        {
            var chart = _editPromptChart != null ? _editPromptChart : (_app != null ? _app.SelectedChart : null);
            if (chart == null) return;
            ClearOverlay();
            _editChartPromptOpen = true;
            _editPromptChart = chart;
            var root = UiKit.Stretch(_overlayRoot, "NewDifficultyOverlay");
            var dim = UiKit.Stretch(root, "Dim");
            UiKit.AddImage(dim, new Color(0.003f, 0.006f, 0.026f, 0.88f), false, true);
            var panel = UiKit.Center(root, "NewDifficultyPanel", 0, 0, 1000, 650);
            UiKit.Round(panel, new Color(0.045f, 0.069f, 0.165f, 0.998f), true);
            UiKit.AddOutline(panel, new Color(0.80f, 0.63f, 0.30f, 0.9f));
            var bar = UiKit.TL(panel, "Accent", 32, 34, 6, 62);
            UiKit.Round(bar, Palette.Gold, false);
            UiKit.LabelTL(panel, "Title", "创建新难度", 58, 24, 600, 54, 40, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(panel, "Sub", "为《" + chart.title + "》新增一个难度；默认复制当前 " + chart.difficulty + " 的整张谱面。", 60, 82, 850, 28, 20, Palette.Muted);

            UiKit.LabelTL(panel, "NameLabel", "新难度名称", 64, 140, 480, 28, 21, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _newDifficultyNameField = UiKit.MakeInput(panel, "NewDifficultyName", 0, 1, 0, 1, 64, -178, 520, 56, SuggestNewDifficultyName(chart), null, 26);
            UiKit.LabelTL(panel, "ValueLabel", "难度值", 624, 140, 280, 28, 21, Palette.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            _newDifficultyValueField = UiKit.MakeInput(panel, "NewDifficultyValue", 0, 1, 0, 1, 624, -178, 250, 56,
                Mathf.Clamp(Mathf.Round((chart.difficultyValue + 1f) * 10f) / 10f, 0.1f, 99.9f).ToString("0.0"), null, 26);
            UiKit.LabelTL(panel, "FieldHint", "名称 1–24 字符，同一首曲目下不能重名；难度值 0.1–99.9。", 64, 246, 850, 26, 17, Palette.Dim);

            var template = UiKit.TL(panel, "TemplateCard", 64, 286, 872, 128);
            UiKit.Round(template, new Color(0.025f, 0.046f, 0.115f, 0.9f), false);
            UiKit.AddOutline(template, new Color(0.25f, 0.38f, 0.68f, 0.7f));
            UiKit.LabelTL(template, "TemplateTitle", "模板：当前  " + chart.difficulty + "  ·  " + chart.difficultyValue.ToString("0.0"),
                20, 10, 820, 32, 22, Palette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.LabelTL(template, "TemplateDesc", "会复制：音符 / 长条 / 黄符 / 跳板 / 地砖与动效 / 演出事件 / BPM 与变速。\n新难度保存为单独的自定义谱面，不覆盖原难度、音频或曲绘。",
                20, 46, 840, 70, 18, Palette.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);

            _newDifficultyPreview = UiKit.LabelTL(panel, "DifficultyColorPreview", "", 64, 426, 872, 28, 18, Palette.Muted);
            _newDifficultyError = UiKit.LabelTL(panel, "NewDifficultyError", "", 64, 474, 872, 42, 20, Palette.Red, TextAnchor.MiddleLeft, FontStyle.Bold, true);
            UpdateNewDifficultyPreview();
            _newDifficultyNameField.onValueChanged.AddListener(_ => UpdateNewDifficultyPreview());
            var backBtn = UiKit.MakeButton(panel, "BackToEditChoiceButton", "‹ 返回", 0, 1, 0, 1, 64, -552, 190, 56,
                () => ShowEditChartPrompt(_editPromptChart), BtnStyle.Ghost, 22);
            UiKit.MakeButton(panel, "ConfirmNewDifficultyButton", "创建新难度并进入编辑", 0, 1, 0, 1, 500, -552, 436, 56,
                ConfirmNewDifficulty, BtnStyle.Gold, 25);
            UiKit.LabelTL(panel, "NewPromptHint", "这一步只会新建谱面；之后在制谱器里修改并保存。", 64, 612, 872, 24, 15, Palette.Dim, TextAnchor.MiddleLeft);
        }

        private void UpdateNewDifficultyPreview()
        {
            if (_newDifficultyPreview == null) return;
            string name = _newDifficultyNameField != null ? (_newDifficultyNameField.text ?? "").Trim() : "";
            var probe = new ChartData { difficulty = name, difficultyKey = name };
            Color c = DifficultyColor(probe);
            _newDifficultyPreview.text = "新难度名称：" + (name.Length > 0 ? name : "（待输入）") + "  ·  固定配色将按此难度名称绑定";
            _newDifficultyPreview.color = name.Length > 0 ? c : Palette.Muted;
        }

        private void ConfirmNewDifficulty()
        {
            if (_newDifficultyError != null) _newDifficultyError.text = "";
            string error;
            if (_app.TryCreateNewDifficultyFromSelected(
                _newDifficultyNameField != null ? _newDifficultyNameField.text : "",
                _newDifficultyValueField != null ? _newDifficultyValueField.text : "", out error))
                return;
            if (_newDifficultyError != null) _newDifficultyError.text = "✕ " + (error ?? "无法创建，请检查输入。");
        }

        public string DevV46PromptProbe()
        {
            return "open=" + _editChartPromptOpen + " chart=" + (_editPromptChart != null ? _editPromptChart.id : "null") +
                   " error=" + (_newDifficultyError != null ? _newDifficultyError.text : "-") +
                   " name=" + (_newDifficultyNameField != null ? _newDifficultyNameField.text : "-") +
                   " value=" + (_newDifficultyValueField != null ? _newDifficultyValueField.text : "-");
        }
    }
}
