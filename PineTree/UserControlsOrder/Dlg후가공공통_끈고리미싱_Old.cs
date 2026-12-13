using System.Windows.Forms;
using System.Drawing;
using PineTree.Classes;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg후가공공통_끈고리미싱_Old : Form, IPostProcessDialog
    {
        public OrderPostProcessSetting Setting { get; private set; }
        public Dlg후가공공통_끈고리미싱_Old() : this(OrderPostProcessSetting.Create("LOOP_SEW")) { }
        public Dlg후가공공통_끈고리미싱_Old(OrderPostProcessSetting setting)
        {
            InitializeComponent();
            var codes = OrderPostProcessSetting.OptionsFor("LOOP_SEW");
            var loop = setting.Parameters.ToLoopSewSettings();
            PostProcessDialogBinding.Select(cbType, codes, loop.TypeCode);
            c1ColorPicker1.Color = ColorTranslator.FromHtml(loop.OuterColor);
            c1ColorPicker2.Color = ColorTranslator.FromHtml(loop.InnerColor);
            PostProcessDialogBinding.Bind(this, btnOK, btnCancel, () =>
            {
                var value = setting.Copy();
                value.Parameters.TypeCode = PostProcessDialogBinding.Selected(cbType, codes);
                value.Parameters.LoopOuterColor = ToHex(c1ColorPicker1.Color);
                value.Parameters.LoopInnerColor = ToHex(c1ColorPicker2.Color);
                return value;
            }, value => Setting = value);
        }

        private static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }
}
