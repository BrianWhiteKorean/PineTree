using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using C1.Win.C1FlexGrid;
using PineTree.Classes;
using PineTree.PdfEngine;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg후가공공통_끈고리미싱 : Form, IPostProcessDialog
    {
        private readonly OrderPostProcessSetting _draft;
        private readonly List<HoleMarkPlacement> _placements;
        private readonly decimal _imageWidthMm;
        private readonly decimal _imageHeightMm;
        private bool _showLegacyPlacement;

        public OrderPostProcessSetting Setting { get; private set; }

        internal static OrderPostProcessSetting CreateEmptySetting()
        {
            var setting = OrderPostProcessSetting.Create("LOOP_SEW");
            setting.Parameters.TypeCode = "FOUR_CORNERS";
            setting.Parameters.LoopPlacements = new List<HoleMarkPlacement>();
            return setting;
        }

        public Dlg후가공공통_끈고리미싱() : this(CreateEmptySetting(), 0, 0) { }

        public Dlg후가공공통_끈고리미싱(OrderPostProcessSetting setting, decimal imageWidthMm, decimal imageHeightMm)
        {
            InitializeComponent();
            _draft = setting.Copy();
            _imageWidthMm = imageWidthMm;
            _imageHeightMm = imageHeightMm;
            var parameters = _draft.Parameters;
            _showLegacyPlacement = parameters.LoopPlacements == null;
            _placements = parameters.LoopPlacements ?? new List<HoleMarkPlacement>();

            colorOuterHole.Color = ColorTranslator.FromHtml(parameters.LoopOuterColor);
            colorInnerHole.Color = ColorTranslator.FromHtml(parameters.LoopInnerColor);
            cbDeployType.DropDownStyle = C1.Win.C1InputPanel.InputComboBoxStyle.DropDownList;
            cbDeployType.SelectedIndex = 0;
            InitializeGrid();

            btnAdd.Click += delegate { AddPlacement(); };
            btnRemove.Click += delegate { RemovePlacement(); };
            cbDeployType.SelectedIndexChanged += delegate { UpdateButtons(); };
            FGrid1.AfterRowColChange += delegate { UpdateButtons(); };
            FGrid1.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                var hit = FGrid1.HitTest(e.X, e.Y);
                if (hit.Type == HitTestTypeEnum.Cell) EditPlacement(hit.Row - FGrid1.Rows.Fixed);
            };
            RefreshGrid(0);

            PostProcessDialogBinding.Bind(this, btnOK, btnCancel, () =>
            {
                var value = _draft.Copy();
                var p = value.Parameters;
                p.LoopOuterColor = ColorHex(colorOuterHole.Color);
                p.LoopInnerColor = ColorHex(colorInnerHole.Color);
                if (!_showLegacyPlacement)
                {
                    p.TypeCode = "FOUR_CORNERS";
                    p.LoopPlacements = new List<HoleMarkPlacement>(_placements);
                    p.ToLoopSewSettings().GetMarkCount((double)_imageWidthMm, (double)_imageHeightMm);
                }
                return value;
            }, value => Setting = value);
        }

        private static string ColorHex(Color color)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }

        private void InitializeGrid()
        {
            FGrid1.Rows.Fixed = 1;
            FGrid1.Cols.Fixed = 0;
            FGrid1.Cols.Count = 3;
            FGrid1.AllowEditing = false;
            FGrid1.AllowSorting = AllowSortingEnum.None;
            FGrid1.AllowDragging = AllowDraggingEnum.None;
            FGrid1.SelectionMode = SelectionModeEnum.Row;
            FGrid1.Styles.Normal.WordWrap = true;
            string[] captions = { "끈고리 종류", "개수", "설정 내용(mm)" };
            int[] widths = { 115, 45, 345 };
            for (int col = 0; col < captions.Length; col++)
            {
                FGrid1.Cols[col].Caption = captions[col];
                FGrid1.Cols[col].Width = widths[col];
            }
        }

        private void RefreshGrid(int selectedIndex)
        {
            int rowCount = _showLegacyPlacement ? 1 : _placements.Count;
            FGrid1.Rows.Count = FGrid1.Rows.Fixed + rowCount;
            if (_showLegacyPlacement)
            {
                int row = FGrid1.Rows.Fixed;
                FGrid1[row, 0] = "기존 배치";
                FGrid1[row, 1] = _draft.Parameters.ToLoopSewSettings().GetMarkCount();
                FGrid1[row, 2] = "배치를 추가하면 새 배치로 전환됩니다.";
            }
            for (int i = 0; i < _placements.Count; i++)
            {
                int row = FGrid1.Rows.Fixed + i;
                var placement = _placements[i];
                if (placement.TypeCode == "CUSTOM_SPACING")
                {
                    bool vertical = placement.HasSideRuns();
                    var first = vertical ? placement.LeftRun : placement.TopRun;
                    var second = vertical ? placement.RightRun : placement.BottomRun;
                    double edgeLength = (double)(vertical ? _imageHeightMm : _imageWidthMm);
                    FGrid1[row, 0] = vertical ? "요청 간격별 (좌·우)" : "요청 간격별 (상·하)";
                    try
                    {
                        int count = PdfLoopSewSettings.GetEdgeRunMarkCount(first, edgeLength)
                            + PdfLoopSewSettings.GetEdgeRunMarkCount(second, edgeLength);
                        bool awaitingSize = edgeLength <= 0 && (first?.Mode == "FIXED" || second?.Mode == "FIXED");
                        FGrid1[row, 1] = awaitingSize ? "-" : count.ToString();
                    }
                    catch (ArgumentException) { FGrid1[row, 1] = "확인 필요"; }
                    FGrid1[row, 2] = RunText(vertical ? "좌측" : "상단", first) + " · " + RunText(vertical ? "우측" : "하단", second);
                    FGrid1.AutoSizeRow(row);
                    continue;
                }
                var edges = placement.Edges;
                FGrid1[row, 0] = "사방 끈고리";
                FGrid1[row, 1] = edges.GetCornerCount();
                FGrid1[row, 2] = $"상 {InsetText(edges.TopMm, edges.TopEnabled)} · 하 {InsetText(edges.BottomMm, edges.BottomEnabled)}"
                    + $" · 좌 {InsetText(edges.LeftMm, edges.LeftEnabled)} · 우 {InsetText(edges.RightMm, edges.RightEnabled)}";
                FGrid1.AutoSizeRow(row);
            }
            if (rowCount > 0)
                FGrid1.Row = FGrid1.Rows.Fixed + Math.Min(selectedIndex, rowCount - 1);
            UpdateButtons();
        }

        private static string RunText(string side, HoleMarkRun run)
        {
            if (run == null) return $"{side} 해제";
            return run.Mode == "UNIFORM" ? $"{side} 균등 {run.Count}개" : $"{side} 기준 간격 {run.SpacingMm:0.###}mm";
        }

        private static string InsetText(double inset, bool enabled)
        {
            return enabled ? $"{inset:0.###}" : $"{inset:0.###} (해제)";
        }

        private void UpdateButtons()
        {
            btnAdd.Enabled = cbDeployType.SelectedIndex >= 0;
            btnAdd.ToolTipText = $"{cbDeployType.SelectedOption?.Text} 추가";
            int index = FGrid1.Row - FGrid1.Rows.Fixed;
            btnRemove.Enabled = index >= 0 && index < _placements.Count;
        }

        private void AddPlacement()
        {
            if (!btnAdd.Enabled) return;
            var placement = ShowPlacement(cbDeployType.SelectedIndex);
            if (placement == null) return;
            _showLegacyPlacement = false;
            _placements.Add(placement);
            RefreshGrid(_placements.Count - 1);
        }

        private void RemovePlacement()
        {
            int index = FGrid1.Row - FGrid1.Rows.Fixed;
            if (index < 0 || index >= _placements.Count) return;
            _placements.RemoveAt(index);
            RefreshGrid(index);
        }

        private void EditPlacement(int index)
        {
            if (index < 0 || index >= _placements.Count) return;
            var existing = _placements[index];
            int placementIndex = existing.TypeCode == "CUSTOM_SPACING" ? (existing.HasSideRuns() ? 2 : 1) : 0;
            var updated = ShowPlacement(placementIndex, existing);
            if (updated == null) return;
            _placements[index] = updated;
            RefreshGrid(index);
        }

        private HoleMarkPlacement ShowPlacement(int placementIndex, HoleMarkPlacement existing = null)
        {
            if (placementIndex == 2)
            {
                using (var dialog = new Dlg끈고리_커스텀_좌우(_imageHeightMm, existing))
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Placement : null;
            }
            if (placementIndex == 1)
            {
                using (var dialog = new Dlg끈고리_커스텀_상단하단(_imageWidthMm, existing))
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Placement : null;
            }
            using (var dialog = new Dlg끈고리_사방끈고리(existing?.Edges))
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Placement : null;
        }
    }
}
