using System.Windows.Forms;
using System.Drawing;
using C1.Win.C1InputPanel;
using PineTree.Classes;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg후가공공통_봉미싱 : Form, IPostProcessDialog
    {
        public OrderPostProcessSetting Setting { get; private set; }
        public Dlg후가공공통_봉미싱() : this(OrderPostProcessSetting.Create("POLE_SEW")) { }
        public Dlg후가공공통_봉미싱(OrderPostProcessSetting setting) : this(setting, 1m) { }

        public Dlg후가공공통_봉미싱(OrderPostProcessSetting setting, decimal sourceScaleDivisor)
        {
            InitializeComponent();
            var draft = setting.Copy();
            var codes = OrderPostProcessSetting.OptionsFor("POLE_SEW");
            PostProcessDialogBinding.Select(cbType, codes, draft.Parameters.TypeCode);
            decimal DefaultLength()
            {
                switch (cbType.SelectedIndex)
                {
                    case 0:
                    case 1: return 100m;
                    case 4: return 80m;
                    default: return 0m;
                }
            }
            decimal length = draft.SeqNo == 0 && draft.Parameters.DimensionMm == 0
                ? DefaultLength() : draft.Parameters.DimensionMm;
            PostProcessDialogBinding.SourceNumber(tbTop, draft.Parameters.PoleTopMm ?? length, sourceScaleDivisor);
            PostProcessDialogBinding.SourceNumber(tbBottom, draft.Parameters.PoleBottomMm ?? length, sourceScaleDivisor);
            PostProcessDialogBinding.SourceNumber(tbLeft, draft.Parameters.PoleLeftMm ?? length, sourceScaleDivisor);
            PostProcessDialogBinding.SourceNumber(tbRight, draft.Parameters.PoleRightMm ?? length, sourceScaleDivisor);
            PostProcessDialogBinding.UpdateSourceDefaultsOnTypeChange(cbType, sourceScaleDivisor, DefaultLength,
                tbTop, tbBottom, tbLeft, tbRight);

            bool roundSlit = draft.Parameters.TypeCode != "ROUND" || draft.Parameters.MakeSlit;
            void ApplySelection()
            {
                draft.Parameters.TypeCode = cbType.SelectedIndex >= 0 ? codes[cbType.SelectedIndex] : null;
                tbTop.Enabled = draft.Parameters.PoleTopEnabled();
                tbBottom.Enabled = draft.Parameters.PoleBottomEnabled();
                tbLeft.Enabled = tbRight.Enabled = draft.Parameters.PoleSidesEnabled();
                c1ColorPicker2.Enabled = chkCutLine.Enabled = draft.Parameters.TypeCode == "ROUND";
                chkCutLine.Checked = chkCutLine.Enabled && roundSlit;
            }
            chkCutLine.CheckedChanged += delegate {
                if (chkCutLine.Enabled) roundSlit = chkCutLine.Checked;
            };
            cbType.SelectedIndexChanged += delegate { ApplySelection(); };
            ApplySelection();
            c1ColorPicker1.Color = ColorTranslator.FromHtml(draft.Parameters.PoleLineColor ?? "#000000");
            c1ColorPicker2.Color = ColorTranslator.FromHtml(draft.Parameters.PoleSlitColor ?? draft.Parameters.PoleLineColor ?? "#000000");
            chkDesignLine.Checked = draft.Parameters.MakeDesignLine;

            decimal? ReadOffset(InputNumericBox input) =>
                input.Enabled ? (decimal?)(PostProcessDialogBinding.Read(input) * sourceScaleDivisor) : null;
            string ReadColor(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            PostProcessDialogBinding.Bind(this, btnOK, btnCancel, () => {
                var value = draft.Copy();
                value.Parameters.TypeCode = PostProcessDialogBinding.Selected(cbType, codes);
                value.Parameters.PoleTopMm = ReadOffset(tbTop);
                value.Parameters.PoleBottomMm = ReadOffset(tbBottom);
                value.Parameters.PoleLeftMm = ReadOffset(tbLeft);
                value.Parameters.PoleRightMm = ReadOffset(tbRight);
                value.Parameters.MakeSlit = chkCutLine.Enabled && chkCutLine.Checked;
                value.Parameters.MakeDesignLine = chkDesignLine.Checked;
                value.Parameters.PoleLineColor = ReadColor(c1ColorPicker1.Color);
                value.Parameters.PoleSlitColor = ReadColor(c1ColorPicker2.Color);
                return value;
            }, value => Setting = value);
        }
    }
}
