using System;
using System.Windows.Forms;
using PineTree.PdfEngine;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg끈고리_커스텀_상단하단 : Form
    {
        public HoleMarkPlacement Placement { get; private set; }

        public Dlg끈고리_커스텀_상단하단() : this(0, null) { }

        internal Dlg끈고리_커스텀_상단하단(decimal imageWidthMm, HoleMarkPlacement existing)
        {
            InitializeComponent();
            if (existing != null) Text += " 수정";
            var readTop = PostProcessDialogBinding.BindLoopEdgeRun(existing?.TopRun, existing == null, chkTopHole, rbTopSameGap, rbTopFixGap,
                inputLabel1, tbTopHoleCount, inputLabel17, tbTopGap);
            var readBottom = PostProcessDialogBinding.BindLoopEdgeRun(existing?.BottomRun, false, chkBottomHole, rbBottomSameGap, rbBottomFixGap,
                inputLabel9, tbBottomHoleCount, inputLabel18, tbBottomGap);

            AcceptButton = btnOK;
            CancelButton = btnCancel;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnOK.Click += delegate
            {
                try
                {
                    var top = readTop();
                    var bottom = readBottom();
                    if (top == null && bottom == null)
                        throw new ArgumentException("상단과 하단 중 끈고리를 만들 구간을 하나 이상 선택해주세요.");
                    PdfLoopSewSettings.GetEdgeRunMarkCount(top, (double)imageWidthMm);
                    PdfLoopSewSettings.GetEdgeRunMarkCount(bottom, (double)imageWidthMm);
                    Placement = new HoleMarkPlacement
                    {
                        TypeCode = "CUSTOM_SPACING",
                        ImageCoordinates = true,
                        TopRun = top,
                        BottomRun = bottom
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
