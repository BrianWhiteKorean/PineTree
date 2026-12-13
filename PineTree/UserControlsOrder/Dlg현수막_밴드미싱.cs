using System.Windows.Forms;
using System.Drawing;
using PineTree.Classes;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg현수막_밴드미싱 : Form, IPostProcessDialog
    {
        public OrderPostProcessSetting Setting { get; private set; }
        public Dlg현수막_밴드미싱() : this(OrderPostProcessSetting.Create("BAND_SEW")) { }
        public Dlg현수막_밴드미싱(OrderPostProcessSetting setting) : this(setting, 1m) { }

        public Dlg현수막_밴드미싱(OrderPostProcessSetting setting, decimal sourceScaleDivisor)
        {
            InitializeComponent();
            var draft = setting.Copy();
            var codes = OrderPostProcessSetting.OptionsFor("BAND_SEW");
            PostProcessDialogBinding.Select(cbType, codes, draft.Parameters.TypeCode);
            decimal DefaultMargin() => cbType.SelectedIndex == 1 ? 40m : 30m;
            decimal margin = draft.SeqNo == 0 && draft.Parameters.DimensionMm == 0
                ? DefaultMargin() : draft.Parameters.DimensionMm;
            PostProcessDialogBinding.SourceNumber(tbLineWidth, margin, sourceScaleDivisor);
            PostProcessDialogBinding.UpdateSourceDefaultsOnTypeChange(cbType, sourceScaleDivisor, DefaultMargin, tbLineWidth);
            c1ColorPicker1.Color = ColorTranslator.FromHtml(draft.Parameters.BandLineColor ?? "#000000");
            PostProcessDialogBinding.Bind(this, btnOK, btnCancel, () => {
                var value = draft.Copy();
                value.Parameters.TypeCode = PostProcessDialogBinding.Selected(cbType, codes);
                value.Parameters.DimensionMm = PostProcessDialogBinding.Read(tbLineWidth) * sourceScaleDivisor;
                var color = c1ColorPicker1.Color;
                value.Parameters.BandLineColor = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
                return value;
            }, value => Setting = value);
        }
    }
}
