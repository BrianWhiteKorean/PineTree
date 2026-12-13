using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.Classes;
using PineTree.UserControlsOrder;

namespace PineTree.UserControls
{
    public partial class UcOrderDesignPad
    {
        private const decimal MinimumBillableArea = 1m;
        private bool m_pricingInitialized;
        private bool m_updatingPricing;
        private int m_productPriceRequestVersion;
        private DataRow m_selectedProductPrice;
        private string m_productPriceStatus = "제품을 선택해주세요";
        private ToolTip m_priceToolTip;
        private IOrderItemEditor m_pricingImageEditor;
        private decimal m_pricingImageWidth, m_pricingImageHeight;
        private int m_pricingImageRevision, m_pricingImagePage;
        private bool m_pricingImageSynchronized;

        private void InitializeOrderPricing()
        {
            if (m_pricingInitialized) return;
            m_pricingInitialized = true;
            tbSpec.ReadOnly = true;
            tbSpec.Enabled = true;
            m_updatingPricing = true;
            try
            {
                foreach (var input in new[] { tbArea, tbAmount, tbWorkSum, tbAccessory, tbTotalAmount })
                    input.ReadOnly = true;
                tbUnitPrice.ReadOnly = false;
                tbImageWidth.ReadOnly = tbImageHeight.ReadOnly = false;
                foreach (var input in new[] { tbArea, tbUnitPrice, tbAmount, tbWorkSum, tbAccessory, tbTotalAmount, tbQty, tbImageWidth, tbImageHeight })
                {
                    input.Culture = 1042;
                    input.UserCultureOverride = false;
                }
                tbArea.FormatType = C1.Win.C1Input.FormatTypeEnum.CustomFormat;
                tbArea.CustomFormat = "#,##0.00";
                foreach (var input in new[] { tbImageWidth, tbImageHeight })
                {
                    input.FormatType = C1.Win.C1Input.FormatTypeEnum.CustomFormat;
                    input.CustomFormat = "#,##0.###";
                    input.ValueChanged += FooterImageSizeChanged;
                }
                foreach (var input in new[] { tbUnitPrice, tbAmount, tbWorkSum, tbAccessory, tbTotalAmount, tbQty })
                {
                    input.FormatType = C1.Win.C1Input.FormatTypeEnum.CustomFormat;
                    input.CustomFormat = "#,##0";
                }
                tbQty.Value = 1m;
                tbQty.ValueChanged += FooterQuantityChanged;
                tbUnitPrice.ValueChanged += FooterUnitPriceChanged;
                m_priceToolTip = new ToolTip();
                Disposed += delegate { ++m_productPriceRequestVersion; m_priceToolTip.Dispose(); };
            }
            finally { m_updatingPricing = false; }
            UpdateOrderPriceSummary(false);
        }

        private void ResetOrderPricing()
        {
            InvalidateSelectedProductPrice();
            m_pricingImageSynchronized = false;
            m_updatingPricing = true;
            try { tbQty.Value = 1m; }
            finally { m_updatingPricing = false; }
            UpdateOrderPriceSummary(false);
        }

        private void InvalidateSelectedProductPrice()
        {
            ++m_productPriceRequestVersion;
            m_selectedProductPrice = null;
            m_productPriceStatus = "제품을 선택해주세요";
            UpdateOrderPriceSummary(false);
        }

        private async void RefreshSelectedProductPrice()
        {
            if (!IsDisposed && !Disposing && m_pricingInitialized)
                await ReloadSelectedProductPriceAsync();
        }

        private async Task ReloadSelectedProductPriceAsync()
        {
            int version = ++m_productPriceRequestVersion;
            m_selectedProductPrice = null;
            string priceCategory = GetSelectedPriceCategory();
            string category = cbCategoryName.SelectedIndex >= 0 ? cbCategoryName.Text.Trim() : null;
            string product = cbItem.Enabled && cbItem.SelectedIndex > 0 ? cbItem.Text.Trim() : null;
            string customer = m_sSelectedCustCode;
            int? equipmentId = m_selectedEquipmentId;
            m_productPriceStatus = string.IsNullOrEmpty(product) ? "제품을 선택해주세요" : "단가 조회 중";
            UpdateOrderPriceSummary(false);
            if (string.IsNullOrEmpty(priceCategory) || string.IsNullOrEmpty(category) || string.IsNullOrEmpty(product)) return;
            try
            {
                using (DataTable prices = await Task.Run(() => PriceItemRepository.GetDesignPadProductPrices(priceCategory, category, product, customer, equipmentId)))
                {
                    if (IsDisposed || Disposing || version != m_productPriceRequestVersion) return;
                    ApplyProductPriceCandidates(prices, customer);
                }
            }
            catch (Exception)
            {
                if (IsDisposed || Disposing || version != m_productPriceRequestVersion) return;
                m_selectedProductPrice = null;
                m_productPriceStatus = "단가를 조회하지 못했습니다. 거래처 또는 제품을 다시 선택해주세요.";
                UpdateOrderPriceSummary(false);
            }
        }

        private static List<DataRow> PreferredProductPrices(DataTable prices, string customer)
        {
            var dedicated = new List<DataRow>();
            var basic = new List<DataRow>();
            customer = (customer ?? string.Empty).Trim();
            foreach (DataRow row in prices.Rows)
            {
                if (row.IsNull("CurrentUnitPrice")) continue;
                decimal price;
                if (!decimal.TryParse(Convert.ToString(row["CurrentUnitPrice"]), out price) || price < 0) continue;
                string rowCustomer = Convert.ToString(row["CustCode"]).Trim();
                if (rowCustomer.Length == 0) basic.Add(row);
                else if (customer.Length > 0 && string.Equals(rowCustomer, customer, StringComparison.Ordinal)) dedicated.Add(row);
            }
            return dedicated.Count > 0 ? dedicated : basic;
        }

        private void ApplyProductPriceCandidates(DataTable prices, string customer)
        {
            var candidates = PreferredProductPrices(prices, customer);
            m_selectedProductPrice = null;
            if (candidates.Count == 1)
            {
                m_selectedProductPrice = candidates[0].Table.Clone().NewRow();
                m_selectedProductPrice.ItemArray = (object[])candidates[0].ItemArray.Clone();
                m_productPriceStatus = string.IsNullOrWhiteSpace(Convert.ToString(candidates[0]["CustCode"]))
                    ? "기본 단가 적용 · 후가공비는 현재 0원 · 부자재 목록 합계 적용 · 부가세 별도"
                    : "거래처 전용 단가 적용 · 후가공비는 현재 0원 · 부자재 목록 합계 적용 · 부가세 별도";
            }
            else m_productPriceStatus = candidates.Count == 0 ? "적용 가능한 단가가 없습니다." : "단가 후보가 여러 개여서 자동 확정할 수 없습니다.";
            UpdateOrderPriceSummary(false);
        }

        private void FooterUnitPriceChanged(object sender, EventArgs e)
        {
            if (m_updatingPricing || !m_pricingInitialized) return;
            bool missing = tbUnitPrice.Value == null || tbUnitPrice.Value == DBNull.Value;
            decimal price = missing ? 0m : Math.Max(0m, Math.Round(GetDecimal(tbUnitPrice.Value), 0, MidpointRounding.AwayFromZero));
            // Invalidate an in-flight catalog lookup so it cannot overwrite the entered price.
            ++m_productPriceRequestVersion;
            if (missing)
            {
                m_selectedProductPrice = null;
                m_productPriceStatus = "단가를 입력해주세요.";
            }
            else
            {
                if (m_selectedProductPrice == null)
                {
                    var prices = new DataTable();
                    prices.Columns.Add("CurrentUnitPrice", typeof(decimal));
                    prices.Columns.Add("CustCode");
                    m_selectedProductPrice = prices.Rows.Add(price, m_sSelectedCustCode);
                }
                else m_selectedProductPrice["CurrentUnitPrice"] = price;
                m_productPriceStatus = "사용자 입력 단가 적용 · 단가표는 변경하지 않습니다.";
            }
            UpdateOrderPriceSummary(false);
        }

        private void FooterQuantityChanged(object sender, EventArgs e)
        {
            if (m_updatingPricing) return;
            decimal quantity = Math.Max(0m, Math.Round(GetDecimal(tbQty.Value), 0, MidpointRounding.AwayFromZero));
            m_updatingPricing = true;
            try
            {
                tbQty.Value = quantity;
                var editor = m_orderEditor as IOrderItemEditor;
                if (editor != null) editor.SetOrderQuantity(quantity);
            }
            finally { m_updatingPricing = false; }
            UpdateOrderPriceSummary(false);
        }

        private void FooterImageSizeChanged(object sender, EventArgs e)
        {
            if (m_updatingPricing || !m_pricingInitialized) return;
            m_updatingPricing = true;
            try
            {
                var input = (C1.Win.C1Input.C1NumericEdit)sender;
                input.Value = Math.Max(0m, GetDecimal(input.Value));
            }
            finally { m_updatingPricing = false; }
            UpdateOrderPriceSummary(false);
        }

        // Refresh from the artwork only when its identity or dimensions change.
        // Quantity, price and accessory updates must retain manually entered sizes.
        private void SynchronizePricingImageSize(IOrderItemEditor editor)
        {
            decimal width = editor == null ? 0m : editor.WidthMm;
            decimal height = editor == null ? 0m : editor.HeightMm;
            if (editor == null && m_sourceDocument != null && m_sourceDocument.CurrentPage != null)
            {
                width = Math.Round((decimal)m_sourceDocument.CurrentPage.SourceWidthMm, 0, MidpointRounding.AwayFromZero);
                height = Math.Round((decimal)m_sourceDocument.CurrentPage.SourceHeightMm, 0, MidpointRounding.AwayFromZero);
            }
            int revision = m_sourceDocument == null ? 0 : m_sourceDocument.Revision;
            int page = m_sourceDocument == null ? 0 : m_sourceDocument.WorkingPage;
            if (m_pricingImageSynchronized && ReferenceEquals(editor, m_pricingImageEditor)
                && width == m_pricingImageWidth && height == m_pricingImageHeight
                && revision == m_pricingImageRevision && page == m_pricingImagePage) return;
            m_pricingImageSynchronized = true;
            m_pricingImageEditor = editor;
            m_pricingImageWidth = width; m_pricingImageHeight = height;
            m_pricingImageRevision = revision; m_pricingImagePage = page;
            tbImageWidth.Value = width;
            tbImageHeight.Value = height;
        }

        private void UpdateOrderPriceSummary(bool useEditorQuantity)
        {
            if (!m_pricingInitialized || m_updatingPricing || IsDisposed || Disposing) return;
            m_updatingPricing = true;
            try
            {
                tbUnitPrice.Enabled = true;
                var editor = m_orderEditor as IOrderItemEditor;
                SynchronizePricingImageSize(editor);
                decimal area = GetDecimal(tbImageWidth.Value) * GetDecimal(tbImageHeight.Value) / 1000000m;
                decimal quantity = Math.Max(0m, Math.Round(useEditorQuantity && editor != null ? editor.Quantity : GetDecimal(tbQty.Value), 0, MidpointRounding.AwayFromZero));
                tbQty.Value = quantity;
                UpdateAutomaticSpecification();
                // Keep the material editor's per-item area; show total billable area in the footer.
                decimal billableArea = area > 0m ? Math.Max(MinimumBillableArea, area) : 0m;
                tbArea.Value = billableArea * quantity;
                tbWorkSum.Value = 0m;
                decimal accessoryTotal = 0m;
                if (m_orderItems != null)
                    foreach (DataRow row in m_orderItems.Rows)
                        if (row.RowState != DataRowState.Deleted) accessoryTotal += GetDecimal(row["TotalAmount"]);
                tbAccessory.Value = accessoryTotal;
                if (m_selectedProductPrice == null)
                {
                    tbUnitPrice.Value = tbAmount.Value = tbTotalAmount.Value = DBNull.Value;
                }
                else
                {
                    decimal unitPrice = GetDecimal(m_selectedProductPrice["CurrentUnitPrice"]);
                    decimal perItem = billableArea * unitPrice;
                    tbUnitPrice.Value = unitPrice;
                    tbAmount.Value = perItem;
                    tbTotalAmount.Value = Math.Round(perItem * quantity + accessoryTotal, 0, MidpointRounding.AwayFromZero);
                }
                if (m_priceToolTip != null)
                {
                    m_priceToolTip.SetToolTip(tbArea, string.Format("총 청구 회배: {0:0.00}㎡ × {1:0}개 / 1개당 실제 면적 {2:0.######}㎡ / 1개당 최소 청구 면적 {3:0.00}㎡", billableArea, quantity, area, MinimumBillableArea));
                    foreach (var input in new[] { tbUnitPrice, tbAmount, tbTotalAmount })
                        m_priceToolTip.SetToolTip(input, m_productPriceStatus + " / 금액은 1개당 금액이며 최종금액에 수량을 한 번 적용합니다. / 1개당 최소 1.00㎡, 선택 제품의 단가 적용");
                }
            }
            finally { m_updatingPricing = false; }
        }
    }
}
