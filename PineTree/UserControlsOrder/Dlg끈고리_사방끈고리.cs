using System;
using System.Windows.Forms;
using PineTree.PdfEngine;

namespace PineTree.UserControlsOrder
{
    public partial class Dlg끈고리_사방끈고리 : Form
    {
        public HoleMarkPlacement Placement { get; private set; }

        public Dlg끈고리_사방끈고리() : this(null) { }

        internal Dlg끈고리_사방끈고리(HoleMarkEdges existing)
        {
            InitializeComponent();
            var toggles = new[] { inputCheckBox1, inputCheckBox2, inputCheckBox3, inputCheckBox4 };
            foreach (var toggle in toggles)
            {
                toggle.ToolTipText = "체크한 방향에 끈고리를 배치합니다. 인접 방향은 모서리를 공유합니다.";
            }
            inputCheckBox1.Checked = existing?.TopEnabled ?? true;
            inputCheckBox2.Checked = existing?.BottomEnabled ?? true;
            inputCheckBox3.Checked = existing?.LeftEnabled ?? true;
            inputCheckBox4.Checked = existing?.RightEnabled ?? true;

            foreach (var toggle in toggles) toggle.CheckedChanged += delegate { UpdateCount(); };
            UpdateCount();
            AcceptButton = btnOK;
            CancelButton = btnCancel;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnOK.Click += delegate
            {
                try
                {
                    var selected = SelectedEdges();
                    if (!selected.HasEnabledEdge()) throw new ArgumentException("끈고리 방향을 하나 이상 선택해주세요.");
                    Placement = new HoleMarkPlacement { TypeCode = "FOUR_CORNERS", Edges = selected };
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (ArgumentException ex)
                {
                    MessageBox.Show(this, ex.Message, "사방 끈고리", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
        }

        private HoleMarkEdges SelectedEdges()
        {
            return new HoleMarkEdges
            {
                TopEnabled = inputCheckBox1.Checked,
                BottomEnabled = inputCheckBox2.Checked,
                LeftEnabled = inputCheckBox3.Checked,
                RightEnabled = inputCheckBox4.Checked
            };
        }

        private void UpdateCount()
        {
            inputGroupHeader1.Text = $"사방 끈고리 ({SelectedEdges().GetCornerCount()}개)";
        }
    }
}
