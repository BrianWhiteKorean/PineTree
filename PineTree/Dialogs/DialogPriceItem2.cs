using C1.Win.C1InputPanel;
using PineTree.Classes;
using System;
using System.Data;
using System.Windows.Forms;

namespace PineTree.Dialogs
{
    public partial class DialogPriceItem2 : Form
    {
        private readonly long? _seqNo;
        private readonly bool _accessory;
        private bool _loading;
        private string _storedBillingBasis;

        public DialogPriceItem2() : this(null, false) { }

        public DialogPriceItem2(long seqNo) : this(seqNo, false) { }

        internal DialogPriceItem2(long? seqNo, bool accessory)
        {
            InitializeComponent();
            _seqNo = seqNo;
            _accessory = accessory;
            Text = accessory ? "부자재 및 악세사리 정보" : "출력상품 정보";
            if (seqNo.HasValue)
            {
                inputGroupHeader1.Text = "상품정보 수정";
                btnAutoItemCode.Enabled = false;
            }
            inputLabel15.Visibility = cbIsActive.Visibility = Visibility.Collapsed;
            inputLabel14.Visibility = tbRemark.Visibility = Visibility.Collapsed;
            tbItemName.MaxLength = 200;
            tbItemCode.MaxLength = 50;
            tbSpecText.MaxLength = 100;

            Load += DialogPriceItem2_Load;
            c1Button1.Click += Save_Click;
            c1Button2.Click += delegate { DialogResult = DialogResult.Cancel; };
            btnDuplCheck.Click += DuplicateCheck_Click;
            btnAutoItemCode.Click += AutoItemCode_Click;
            cbCategory.SelectedIndexChanged += Category_SelectedIndexChanged;
        }

        private void DialogPriceItem2_Load(object sender, EventArgs e)
        {
            _loading = true;
            try
            {
                DataRow item = _seqNo.HasValue ? PriceItemRepository.GetPineTreeItem(_seqNo.Value, _accessory) : null;
                if (_seqNo.HasValue && item == null)
                    throw new InvalidOperationException("수정할 품목을 찾을 수 없습니다.");

                using (DataTable categories = PriceItemRepository.GetPineTreeItemCategoryOptions(null, _accessory))
                    FillCombo(cbCategory, categories, "Name", false);
                if (item != null)
                    cbCategory.SelectedIndex = cbCategory.Items.IndexOfText(Convert.ToString(item["PriceCategory"]));
                LoadCategoryNames();

                using (DataTable units = CommonCodeRepository.GetItems("단위"))
                    FillCombo(cbUnit, units, "ItemName", true);
                using (DataTable billingBases = CommonCodeRepository.GetItems("단가적용기준"))
                    FillCombo(cbBillingBasis, billingBases, "ItemName", false);

                if (item != null)
                {
                    if (cbCategory.SelectedIndex >= 0)
                    {
                        string categoryName = Convert.ToString(item["CategoryName"]);
                        if (_accessory)
                            cbCategoryName.SelectedIndex = cbCategoryName.Items.IndexOfText(categoryName);
                        else
                            SelectComboText(cbCategoryName, categoryName);
                    }
                    tbItemName.Text = Convert.ToString(item["PriceItemName"]);
                    tbItemCode.Text = Convert.ToString(item["ItemCode"]);
                    tbSpecText.Text = Convert.ToString(item["SpecText"]);
                    SelectComboText(cbUnit, Convert.ToString(item["UnitName"]));
                    _storedBillingBasis = Convert.ToString(item["BillingBasis"]);
                    cbBillingBasis.SelectedIndex = cbBillingBasis.Items.IndexOfText(GetBillingBasisLabel(_storedBillingBasis));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.Cancel;
            }
            finally
            {
                _loading = false;
            }
        }

        private void Category_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading) return;
            try
            {
                LoadCategoryNames();
            }
            catch (Exception ex)
            {
                FillCombo(cbCategoryName, null, "Name", allowEmpty: !_accessory);
                MessageBox.Show(this, "품목분류를 불러오지 못했습니다.\r\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void LoadCategoryNames()
        {
            string category = cbCategory.SelectedIndex >= 0 ? cbCategory.Text.Trim() : string.Empty;
            using (DataTable categoryNames = category.Length == 0 ? null : PriceItemRepository.GetPineTreeItemCategoryOptions(category, _accessory))
                FillCombo(cbCategoryName, categoryNames, "Name", allowEmpty: !_accessory);
        }

        private static void FillCombo(InputComboBox combo, DataTable source, string column, bool allowEmpty)
        {
            combo.Items.Clear();
            if (allowEmpty) combo.Items.AddText(string.Empty);
            if (source != null)
            {
                foreach (DataRow row in source.Rows)
                {
                    string value = Convert.ToString(row[column]);
                    if (!string.IsNullOrWhiteSpace(value) && !combo.Items.ContainsText(value))
                        combo.Items.AddText(value);
                }
            }
            combo.SelectedIndex = combo.Items.Count == 0 ? -1 : 0;
        }

        private static void SelectComboText(InputComboBox combo, string value)
        {
            if (!combo.Items.ContainsText(value)) combo.Items.AddText(value);
            combo.SelectedIndex = combo.Items.IndexOfText(value);
        }

        private static string GetBillingBasisLabel(string value)
        {
            switch (value)
            {
                case "AREA": return "면적";
                case "QTY": return "수량";
                case "SET": return "세트";
                case "LENGTH": return "길이";
                default: return value;
            }
        }

        private void Save_Click(object sender, EventArgs e)
        {
            string category = cbCategory.Text.Trim();
            string itemName = tbItemName.Text.Trim();
            string itemCode = tbItemCode.Text.Trim();
            if (cbCategory.SelectedIndex < 0 || category.Length == 0 || itemName.Length == 0 || itemCode.Length == 0)
            {
                MessageBox.Show(this, "카테고리, 품목명, 품목코드를 입력해주세요.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                if (PriceItemRepository.ExistsPineTreeItemCode(itemCode, _seqNo, _accessory))
                {
                    MessageBox.Show(this, "동일한 품목코드가 존재합니다.",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string billingBasis = cbBillingBasis.Text;
                if (_seqNo.HasValue && (cbBillingBasis.SelectedIndex < 0 || billingBasis == GetBillingBasisLabel(_storedBillingBasis)))
                    billingBasis = _storedBillingBasis;
                PriceItemRepository.SavePineTreeItem(_seqNo, category, cbCategoryName.Text, itemName,
                    itemCode, tbSpecText.Text, cbUnit.Text, billingBasis, _accessory);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "품목을 저장하지 못했습니다.\r\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AutoItemCode_Click(object sender, EventArgs e)
        {
            try
            {
                tbItemCode.Text = PriceItemRepository.GetNextPineTreeItemCode(DateTime.Today.Year, _accessory);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "품목코드를 자동할당하지 못했습니다.\r\n" + ex.Message,
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void DuplicateCheck_Click(object sender, EventArgs e)
        {
            string itemCode = tbItemCode.Text.Trim();
            if (itemCode.Length == 0)
            {
                MessageBox.Show(this, "품목코드를 입력해주세요.", "중복체크", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                bool exists = PriceItemRepository.ExistsPineTreeItemCode(itemCode, _seqNo, _accessory);
                MessageBox.Show(this, exists ? "동일한 품목코드가 존재합니다." : "사용 가능한 품목코드입니다.",
                    "중복체크", MessageBoxButtons.OK, exists ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "품목코드 중복을 확인하지 못했습니다.\r\n" + ex.Message,
                    "중복체크", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}

