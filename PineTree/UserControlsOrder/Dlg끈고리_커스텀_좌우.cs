using System;
using System.Windows.Forms;
using PineTree.PdfEngine;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg끈고리_커스텀_좌우 : Form
    {
        public HoleMarkPlacement Placement { get; private set; }

        public Dlg끈고리_커스텀_좌우() : this(0, null) { }

        internal Dlg끈고리_커스텀_좌우(decimal imageHeightMm, HoleMarkPlacement existing)
        {
            InitializeComponent();
            if (existing != null) Text += " 수정";
            var readLeft = PostProcessDialogBinding.BindLoopEdgeRun(existing?.LeftRun, existing == null, chkLeftHole, rbLeftSameGap, rbLeftFixGap,
                inputLabel1, tbLeftHoleCount, inputLabel17, tbLeftGap);
            var readRight = PostProcessDialogBinding.BindLoopEdgeRun(existing?.RightRun, false, chkRightHole, rbRightSameGap, rbRightFixGap,
                inputLabel9, tbRightHoleCount, inputLabel18, tbRightGap);

            AcceptButton = btnOK;
            CancelButton = btnCancel;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnOK.Click += delegate
            {
                try
                {
                    var left = readLeft();
                    var right = readRight();
                    if (left == null && right == null)
                        throw new ArgumentException("좌측과 우측 중 끈고리를 만들 구간을 하나 이상 선택해주세요.");
                    PdfLoopSewSettings.GetEdgeRunMarkCount(left, (double)imageHeightMm);
                    PdfLoopSewSettings.GetEdgeRunMarkCount(right, (double)imageHeightMm);
                    Placement = new HoleMarkPlacement
                    {
                        TypeCode = "CUSTOM_SPACING",
                        ImageCoordinates = true,
                        LeftRun = left,
                        RightRun = right
                    };
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (ArgumentException ex)
                {
                    MessageBox.Show(this, ex.Message, "요청 간격별 끈고리", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
        }
    }
}
