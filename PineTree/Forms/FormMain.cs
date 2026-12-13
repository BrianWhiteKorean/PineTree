using System;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.UserControls;
using PineTree.Dialogs;
using PineTree.Classes;

namespace PineTree.Forms
{
    public partial class FormMain : Form
    {
        private static FormMain _instance;
        private UcContainer _managementContainer;
        private UcDesignModeContainer _designModeContainer;
        private Panel _modeSwitchPanel;
        private Button _modeButton;
        private Panel _rightModeSwitchPanel;
        private bool _isManagementMode = true;
        private Task<DataTable> _prefetchedOrderCombos;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;


                return cp;
            }
        }

        public static FormMain Instance
        {
            get
            {
                if (_instance == null || _instance.IsDisposed)
                {
                    _instance = new FormMain();
                }

                return _instance;
            }
        }

        public FormMain()
        {
            if (_instance != null && !_instance.IsDisposed && LicenseManager.UsageMode != LicenseUsageMode.Designtime)
            {
                throw new InvalidOperationException("FormMain is a singleton. Use FormMain.Instance.");
            }

            _instance = this;

            InitializeComponent();

            _managementContainer = new UcContainer();
            _managementContainer.Dock = DockStyle.Fill;
            panel1.Controls.Add(_managementContainer);
            InitializeModeControls();

            Text = "소나무그래픽 - Ver. 0.86[20261209_1]";
        }

        private void InitializeModeControls()
        {
            _modeSwitchPanel = new Panel
            {
                Name = "modeSwitchPanel",
                BackColor = UiTheme.TopBarBackground,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(panel1.ClientSize.Width - UiTheme.ModeSwitchAreaWidth, 0),
                Size = new Size(UiTheme.ModeSwitchAreaWidth, UiTheme.TopBarHeight)
            };
            _modeButton = CreateModeButton("modeButton", "디자인 모드로 변경");
            _modeButton.FlatAppearance.BorderSize = 0;
            _modeButton.Click += delegate { SwitchMode(!_isManagementMode); };
            _modeSwitchPanel.Controls.Add(_modeButton);
            panel1.Controls.Add(_modeSwitchPanel);
            _modeSwitchPanel.BringToFront();

            const int preserveButtonWidth = 250;
            const int buttonGap = 10;
            int designSwitchWidth = UiTheme.ModeSwitchAreaWidth + preserveButtonWidth + buttonGap;
            _rightModeSwitchPanel = new Panel
            {
                Name = "rightModeSwitchPanel",
                BackColor = UiTheme.TopBarBackground,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(panel1.ClientSize.Width - designSwitchWidth, 0),
                Size = new Size(designSwitchWidth, UiTheme.TopBarHeight),
                Visible = false
            };
            var rightModeButton = CreateModeButton("rightModeButton", "관리 모드로 변경");
            rightModeButton.FlatAppearance.BorderSize = 0;
            var preserveModeButton = CreateModeButton("preserveModeButton", "관리모드로 변경(작업내용 보존)");
            preserveModeButton.FlatAppearance.BorderSize = 0;
            preserveModeButton.Width = preserveButtonWidth;
            preserveModeButton.Click += ModeButton_Click;
            rightModeButton.Left = preserveModeButton.Right + buttonGap;
            rightModeButton.Click += DiscardDesignWorkButton_Click;
            _rightModeSwitchPanel.Controls.Add(preserveModeButton);
            _rightModeSwitchPanel.Controls.Add(rightModeButton);
            panel1.Controls.Add(_rightModeSwitchPanel);
        }

        private static Button CreateModeButton(string name, string text)
        {
            return new Button
            {
                Name = name,
                Text = text,
                AccessibleName = text,
                ForeColor = UiTheme.TextPrimary,
                BackColor = Color.FromArgb(31, 47, 86),
                Font = new Font("맑은 고딕", 9F, FontStyle.Bold, GraphicsUnit.Point, 129),
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Location = new Point(5, 15),
                Size = new Size(170, 28)
            };
        }

        private void ModeButton_Click(object sender, EventArgs e)
        {
            SwitchMode(false);
        }

        private void DiscardDesignWorkButton_Click(object sender, EventArgs e)
        {
            SwitchMode(true);
        }

        private void SwitchMode(bool discardDesignWork)
        {
            try
            {
                UcDesignModeContainer discardedContainer = discardDesignWork && !_isManagementMode ? _designModeContainer : null;
                if (discardedContainer != null && discardedContainer.IsSavingOrder)
                {
                    MessageBox.Show(this, "주문 저장이 완료된 후 다시 눌러주세요.", "화면 전환",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (discardedContainer != null && discardedContainer.HasDraftChanges &&
                    MessageBox.Show(this, "현재 작업을 초기화하고 관리모드로 돌아갑니다. 계속할까요?\r\n\r\n(초기화하지 않고 관리모드로 돌아가려면 다른 버튼을 이용하세요)", "화면 전환",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;

                SetManagementMode(!_isManagementMode);
                if (discardedContainer != null)
                {
                    _designModeContainer = null;
                    discardedContainer.Dispose();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "모드 전환 중 오류가 발생했습니다.\r\n" + ex.Message,
                    "화면 전환", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void DesignModeContainer_OrderSaved(object sender, EventArgs e)
        {
            _managementContainer.RefreshDashboardOrders();
        }

        private void DesignModeContainer_ManagementModeRequested(object sender, EventArgs e)
        {
            if (!_isManagementMode) ModeButton_Click(sender, e);
        }

        private void SetManagementMode(bool managementMode)
        {
            panel1.SuspendLayout();
            try
            {
                if (!managementMode) EnsureDesignModeContainer();
                if (!managementMode) Debug.WriteLine("[DesignMode] Applying design layout");
                _managementContainer.Visible = managementMode;
                if (_designModeContainer != null) _designModeContainer.Visible = !managementMode;
                Control activeContainer = managementMode ? (Control)_managementContainer : _designModeContainer;
                activeContainer.BringToFront();
                _modeSwitchPanel.BringToFront();
                _rightModeSwitchPanel.Visible = !managementMode;
                if (!managementMode) _rightModeSwitchPanel.BringToFront();
                _isManagementMode = managementMode;
                _modeSwitchPanel.Anchor = AnchorStyles.Top | (managementMode ? AnchorStyles.Right : AnchorStyles.Left);
                _modeSwitchPanel.Left = managementMode ? panel1.ClientSize.Width - _modeSwitchPanel.Width : 0;
                _modeButton.Text = managementMode ? "디자인 모드로 변경" : "관리 모드로 변경";
                _modeButton.AccessibleName = _modeButton.Text;
            }
            finally
            {
                panel1.ResumeLayout(true);
            }
            if (!managementMode) Debug.WriteLine("[DesignMode] Design layout ready for painting");
        }

        private void EnsureDesignModeContainer()
        {
            if (_designModeContainer != null) return;

            Debug.WriteLine("[DesignMode] Creating designer controls");
            var container = new UcDesignModeContainer(_prefetchedOrderCombos) { Visible = false };
            container.OrderSaved += DesignModeContainer_OrderSaved;
            container.ManagementModeRequested += DesignModeContainer_ManagementModeRequested;
            panel1.Controls.Add(container);
            _designModeContainer = container;
            _prefetchedOrderCombos = null;
            Debug.WriteLine("[DesignMode] Designer controls created");
        }

        private static async Task<DataTable> PrefetchOrderCombosAsync()
        {
            try
            {
                return await Task.Run(CommonCodeRepository.GetOrderEntryItems).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Trace.TraceWarning("주문 공통코드 사전 조회 실패: {0}", ex.GetType().Name);
                return null;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || _isManagementMode || e.CloseReason != CloseReason.UserClosing) return;

            using (var dialog = new DialogDesignModeExit1())
            {
                DialogResult result = dialog.ShowDialog(this);
                if (result == DialogResult.Yes) return;
                e.Cancel = true;
                if (result == DialogResult.Retry)
                    ModeButton_Click(this, EventArgs.Empty);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Update();

            using (LoginDlg login = new LoginDlg(this))
            {
                if (login.ShowDialog(this) != DialogResult.OK)
                {
                    Close();
                    return;
                }
            }

            foreach (Control control in panel1.Controls)
            {
                UcContainer container = control as UcContainer;
                if (container != null)
                {
                    container.RefreshUserInfo();
                }
            }

            _prefetchedOrderCombos = PrefetchOrderCombosAsync();
            Disposed += async delegate
            {
                Task<DataTable> pending = _prefetchedOrderCombos;
                if (pending == null) return;
                _prefetchedOrderCombos = null;
                (await pending.ConfigureAwait(false))?.Dispose();
            };
        }
    }
}
