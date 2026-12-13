using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.Classes;
using PineTree.Dialogs;

namespace PineTree.UserControls
{
    public class UcDesignModeContainer : UserControl
    {
        private readonly UcOrderDesignPad _orderDesigner;

        internal bool IsSavingOrder => _orderDesigner.IsSavingOrder;
        internal bool HasDraftChanges => _orderDesigner.HasDraftChanges;

        public event EventHandler OrderSaved;
        public event EventHandler ManagementModeRequested;

        public UcDesignModeContainer() : this(new UcOrderDesignPad(loadOrderCombosOnDisplay: true)) { }

        internal UcDesignModeContainer(Task<DataTable> prefetchedOrderCombos)
            : this(new UcOrderDesignPad(loadOrderCombosOnDisplay: true, prefetchedOrderCombos: prefetchedOrderCombos)) { }

        internal UcDesignModeContainer(UcOrderDesignPad orderDesigner)
        {
            Dock = DockStyle.Fill;
            BackColor = UiTheme.AppBackground;
            _orderDesigner = orderDesigner;
            _orderDesigner.Dock = DockStyle.Fill;
            _orderDesigner.OrderSaved += OrderDesigner_OrderSaved;
            _orderDesigner.CancelRequested += OrderDesigner_CancelRequested;
            Controls.Add(_orderDesigner);
            Controls.Add(new Panel
            {
                Dock = DockStyle.Top,
                Height = UiTheme.TopBarHeight,
                BackColor = UiTheme.TopBarBackground
            });
        }

        private void OrderDesigner_OrderSaved(object sender, EventArgs e)
        {
            EventHandler handler = OrderSaved;
            if (handler != null) handler(this, EventArgs.Empty);
            if (e is OrderSavedForWorkOrderEventArgs) return;
            using (var dialog = new DialogOrderSaved())
            {
                DialogResult result = dialog.ShowDialog(this);
                _orderDesigner.ResetNewOrder();
                if (result == DialogResult.No)
                    ManagementModeRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        private void OrderDesigner_CancelRequested(object sender, EventArgs e)
        {
            if (MessageBox.Show(this, "작성 중인 내용을 지우고 새 주문을 준비할까요?", "새 주문",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _orderDesigner.ResetNewOrder();
            }
        }
    }
}
