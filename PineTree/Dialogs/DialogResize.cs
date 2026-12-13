using System;
using System.Globalization;
using System.Windows.Forms;
using C1.Win.C1InputPanel;

namespace PineTree.Dialogs
{
    public partial class DialogResize : Form
    {
        private decimal _sourceWidth;
        private decimal _sourceHeight;
        private int _dimensionDecimals;
        private bool _updatingDimensions;
        private bool _heightEditedLast;

        internal double ScaleX { get; private set; }
        internal double ScaleY { get; private set; }

        public DialogResize()
        {
            InitializeComponent();
            StartPosition = FormStartPosition.CenterParent;
            AcceptButton = c1Button1;
            CancelButton = c1Button2;
            c1Button2.DialogResult = DialogResult.Cancel;
            c1Button2.CausesValidation = false;
            rbPercent.GroupName = rbSize.GroupName = "ResizeMode";
            c1Button1.Click += ConfirmResize;
            rbPercent.CheckedChanged += ModeChanged;
            rbSize.CheckedChanged += ModeChanged;
            chkKeepRatio.CheckedChanged += delegate { UpdateLinkedDimension(_heightEditedLast); };
            tbWidth.ValueChanged += delegate { DimensionChanged(false); };
            tbHeight.ValueChanged += delegate { DimensionChanged(true); };
            inputLabelPercentPixel.Text = "%";
            rbPercent.Checked = true;
            chkKeepRatio.Checked = true;
            UpdateInputs();
        }

        internal DialogResize(double width, double height, bool usePixels, int pageCount)
            : this()
        {
            _sourceWidth = (decimal)width;
            _sourceHeight = (decimal)height;
            _dimensionDecimals = usePixels ? 0 : 2;
            string unit = usePixels ? "픽셀" : "mm";
            inputLabelPixel.Text = usePixels ? "픽셀 크기" : "디자인 크기";
            inputLabelWidthPixel.Text = inputLabelHeightPixel.Text = unit;
            if (pageCount > 1)
                Text += " · 전체 페이지";

            ConfigureNumber(tbPercent, 2, 0.01m, 100000m, 100m);
            decimal minimum = usePixels ? 1m : 0.01m;
            ConfigureNumber(tbWidth, _dimensionDecimals, minimum, Math.Max(_sourceWidth, 1000000m), _sourceWidth);
            ConfigureNumber(tbHeight, _dimensionDecimals, minimum, Math.Max(_sourceHeight, 1000000m), _sourceHeight);
        }

        private static void ConfigureNumber(InputNumericBox input, int decimals, decimal min, decimal max, decimal value)
        {
            input.Maximum = max;
            input.Minimum = min;
            input.DecimalPlaces = decimals;
            // ComponentOne also uses the format to limit the number of digits typed.
            int integerDigits = decimal.Truncate(max).ToString(CultureInfo.InvariantCulture).Length;
            string integerFormat = new string('#', integerDigits - 1) + "0";
            input.Format = decimals == 0 ? integerFormat : integerFormat + "." + new string('#', decimals);
            input.Value = Math.Max(min, Math.Round(value, decimals, MidpointRounding.AwayFromZero));
        }

        private void ModeChanged(object sender, EventArgs e)
        {
            UpdateInputs();
        }

        private void UpdateInputs()
        {
            tbPercent.Enabled = inputLabelPercentPixel.Enabled = rbPercent.Checked;
            bool absolute = rbSize.Checked;
            chkKeepRatio.Enabled = inputLabelPixel.Enabled = inputSeparator1.Enabled = absolute;
            inputLabelWidth.Enabled = tbWidth.Enabled = inputLabelWidthPixel.Enabled = absolute;
            inputLabelHeight.Enabled = tbHeight.Enabled = inputLabelHeightPixel.Enabled = absolute;
        }

        private void DimensionChanged(bool heightEdited)
        {
            if (_updatingDimensions || !rbSize.Checked) return;
            _heightEditedLast = heightEdited;
            UpdateLinkedDimension(heightEdited);
        }

        private void UpdateLinkedDimension(bool heightEdited)
        {
            if (!rbSize.Checked || !chkKeepRatio.Checked || _sourceWidth <= 0 || _sourceHeight <= 0)
                return;
            var edited = heightEdited ? tbHeight : tbWidth;
            if (edited.ValueIsNull || edited.Value <= 0) return;
            var linked = heightEdited ? tbWidth : tbHeight;
            decimal value = heightEdited
                ? edited.Value * _sourceWidth / _sourceHeight
                : edited.Value * _sourceHeight / _sourceWidth;
            value = Math.Round(value, _dimensionDecimals, MidpointRounding.AwayFromZero);
            _updatingDimensions = true;
            try { linked.Value = Math.Max(linked.Minimum, Math.Min(linked.Maximum, value)); }
            finally { _updatingDimensions = false; }
        }

        private void ConfirmResize(object sender, EventArgs e)
        {
            if (c1InputPanel1.ContainsFocus) c1Button1.Focus();
            if (!ValidateChildren()) return;
            bool valid = rbPercent.Checked
                ? !tbPercent.ValueIsNull && tbPercent.Value > 0
                : rbSize.Checked && !tbWidth.ValueIsNull && !tbHeight.ValueIsNull && tbWidth.Value > 0 && tbHeight.Value > 0;
            if (!valid || _sourceWidth <= 0 || _sourceHeight <= 0)
            {
                MessageBox.Show(this, "0보다 큰 크기 또는 백분율을 입력해주세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (rbPercent.Checked)
                ScaleX = ScaleY = (double)(tbPercent.Value / 100m);
            else
            {
                ScaleX = (double)(tbWidth.Value / _sourceWidth);
                ScaleY = (double)(tbHeight.Value / _sourceHeight);
                if (chkKeepRatio.Checked)
                    ScaleX = ScaleY = _heightEditedLast ? ScaleY : ScaleX;
            }
            DialogResult = DialogResult.OK;
        }
    }
}
