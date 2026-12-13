using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.Classes;

namespace PineTree.UserControls
{
    public partial class UcPriceList : UserControl
    {
        private const string AllText = "[전체]";
        private DataTable _prices;
        private bool _isInitializingCombo;
        private int _categoryComboLoadVersion;
        private int _categoryNameComboLoadVersion;
        private int _priceItemsLoadVersion;

        private sealed class EquipmentFilterItem
        {
            public int EquipmentId { get; set; }
            public string EquipmentName { get; set; }
            public override string ToString() { return EquipmentName; }
        }

        public UcPriceList()
        {
            InitializeComponent();
            cbEquipment.DropDownStyle = C1.Win.C1Input.DropDownStyle.DropDownList;
            cbCategory.DropDownStyle = C1.Win.C1Input.DropDownStyle.DropDownList;
            cbCategoryName.DropDownStyle = C1.Win.C1Input.DropDownStyle.DropDownList;
            cbEquipment.Items.Add(AllText);
            cbEquipment.SelectedIndex = 0;
            Load += UcPriceList_Load;
            btnSelect.Click += async delegate { await LoadPriceItemsAsync(); };
            tbPriceItemName.KeyDown += SearchTextBox_KeyDown;
            cbCategory.SelectedIndexChanged += cbCategory_SelectedIndexChanged;
            cbEquipment.SelectedIndexChanged += cbEquipment_SelectedIndexChanged;
            cbCategoryName.SelectedIndexChanged += delegate { if (!_isInitializingCombo) ++_priceItemsLoadVersion; };
            tbPriceItemName.TextChanged += delegate { ++_priceItemsLoadVersion; };
            Disposed += delegate { if (_prices != null) _prices.Dispose(); };

            priceItemGrid.Columns.Add(new PagedGridColumn("PriceItemName", "상품", 0, ContentAlignment.MiddleLeft));
            priceItemGrid.Columns.Add(new PagedGridColumn("BasePrice", "기준단가", 170, ContentAlignment.MiddleRight));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceA", "A단가", 170, ContentAlignment.MiddleRight));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceB", "B단가", 170, ContentAlignment.MiddleRight));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceC", "C단가", 170, ContentAlignment.MiddleRight));
            priceItemGrid.PageChanged += delegate { BindPage(); };
            priceItemGrid.Resize += delegate { ResizePage(); };
            ResizePage();
        }

        private async void UcPriceList_Load(object sender, EventArgs e)
        {
            await LoadComboBoxesAsync();
            await LoadPriceItemsAsync();
        }

        private async void SearchTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            e.SuppressKeyPress = true;
            await LoadPriceItemsAsync();
        }

        private async void cbCategory_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isInitializingCombo)
            {
                return;
            }

            ++_priceItemsLoadVersion;
            try { await LoadCategoryNameComboAsync(); }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show("품목분류를 불러오지 못했습니다.\r\n" + ex.Message, "상품별 단가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void cbEquipment_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_isInitializingCombo) return;
            ++_priceItemsLoadVersion;
            try { await LoadCategoryComboAsync(AllText); }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show("장비별 분류를 불러오지 못했습니다.\r\n" + ex.Message, "상품별 단가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task LoadComboBoxesAsync()
        {
            try
            {
                string selectedCategory = cbCategory.Text;
                string selectedCategoryName = cbCategoryName.Text;
                int? selectedEquipmentId = GetSelectedEquipmentId();

                _isInitializingCombo = true;
                cbEquipment.Enabled = btnSelect.Enabled = false;
                await LoadEquipmentComboAsync(selectedEquipmentId);
                if (IsDisposed || Disposing) return;
                await LoadCategoryComboAsync(selectedCategory, selectedCategoryName);
            }
            catch (Exception ex)
            {
                MessageBox.Show("조회조건을 불러오지 못했습니다.\r\n" + ex.Message, "상품별 단가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _isInitializingCombo = false;
                if (!IsDisposed && !Disposing) cbEquipment.Enabled = btnSelect.Enabled = true;
            }
        }

        private int? GetSelectedEquipmentId()
        {
            int index = cbEquipment.SelectedIndex;
            var item = index >= 0 ? cbEquipment.Items[index] as EquipmentFilterItem : null;
            return item == null ? (int?)null : item.EquipmentId;
        }

        private async Task LoadEquipmentComboAsync(int? selectedEquipmentId)
        {
            DataTable equipment = await Task.Run(() => PriceItemRepository.GetEquipment());
            if (IsDisposed || Disposing) return;
            cbEquipment.Items.Clear();
            cbEquipment.Items.Add(AllText);
            int selectedIndex = 0;
            foreach (DataRow row in equipment.Rows)
            {
                int id = Convert.ToInt32(row["EquipmentId"]);
                cbEquipment.Items.Add(new EquipmentFilterItem { EquipmentId = id, EquipmentName = Convert.ToString(row["EquipmentName"]) });
                if (selectedEquipmentId == id) selectedIndex = cbEquipment.Items.Count - 1;
            }
            cbEquipment.SelectedIndex = selectedIndex;
        }

        private void BindFilterCombo(C1.Win.C1Input.C1ComboBox combo, DataTable source, string column, string selectedText)
        {
            bool wasInitializing = _isInitializingCombo;
            _isInitializingCombo = true;
            try
            {
                combo.Items.Clear();
                combo.Items.Add(AllText);
                if (source != null)
                    foreach (DataRow row in source.Rows)
                    {
                        string text = Convert.ToString(row[column]);
                        if (!combo.Items.Contains(text)) combo.Items.Add(text);
                    }
                SelectComboItem(combo, selectedText);
            }
            finally { _isInitializingCombo = wasInitializing; }
        }

        private async Task LoadCategoryComboAsync(string selectedText, string selectedCategoryName = AllText)
        {
            int version = ++_categoryComboLoadVersion;
            ++_categoryNameComboLoadVersion;
            int? equipmentId = GetSelectedEquipmentId();
            cbCategory.Enabled = cbCategoryName.Enabled = btnSelect.Enabled = false;
            BindFilterCombo(cbCategory, null, "PriceCategory", AllText);
            BindFilterCombo(cbCategoryName, null, "CategoryName", AllText);
            try
            {
                DataTable categories = await Task.Run(() => PriceItemRepository.GetPriceCategories(equipmentId));
                if (IsDisposed || Disposing || version != _categoryComboLoadVersion) return;
                BindFilterCombo(cbCategory, categories, "PriceCategory", selectedText);
                await LoadCategoryNameComboAsync(selectedCategoryName);
            }
            finally
            {
                if (!IsDisposed && !Disposing && version == _categoryComboLoadVersion)
                    cbCategory.Enabled = cbCategoryName.Enabled = btnSelect.Enabled = true;
            }
        }

        private async Task LoadCategoryNameComboAsync(string selectedText)
        {
            int version = ++_categoryNameComboLoadVersion;
            int? equipmentId = GetSelectedEquipmentId();
            string priceCategory = GetSelectedValue(cbCategory);
            cbCategoryName.Enabled = btnSelect.Enabled = false;
            BindFilterCombo(cbCategoryName, null, "CategoryName", AllText);
            try
            {
                DataTable categoryNames = await Task.Run(() => PriceItemRepository.GetCategoryNames(priceCategory, equipmentId));
                if (IsDisposed || Disposing || version != _categoryNameComboLoadVersion) return;
                BindFilterCombo(cbCategoryName, categoryNames, "CategoryName", selectedText);
            }
            finally
            {
                if (!IsDisposed && !Disposing && version == _categoryNameComboLoadVersion)
                    cbCategoryName.Enabled = btnSelect.Enabled = true;
            }
        }

        private Task LoadCategoryNameComboAsync()
        {
            return LoadCategoryNameComboAsync(AllText);
        }

        private async Task LoadPriceItemsAsync()
        {
            if (IsDisposed || Disposing || !btnSelect.Enabled) return;
            int version = ++_priceItemsLoadVersion;
            string category = GetSelectedValue(cbCategory);
            string categoryName = GetSelectedValue(cbCategoryName);
            string itemName = tbPriceItemName.Text;
            int? equipmentId = GetSelectedEquipmentId();
            try
            {
                DataTable prices = await Task.Run(() => PriceItemRepository.GetProductGradePrices(category, categoryName, itemName, equipmentId));
                if (IsDisposed || Disposing || version != _priceItemsLoadVersion)
                {
                    prices.Dispose();
                    return;
                }

                if (_prices != null) _prices.Dispose();
                _prices = prices;
                priceItemGrid.TotalCount = prices.Rows.Count;
                priceItemGrid.PageIndex = 1;
                BindPage();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && version == _priceItemsLoadVersion)
                    MessageBox.Show(this, "상품별 단가를 조회하지 못했습니다.\r\n" + ex.Message,
                        "상품별 단가", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ResizePage()
        {
            priceItemGrid.PageSize = Math.Max(1, (priceItemGrid.Height - 36 - 52) / 41);
            BindPage();
        }

        private void BindPage()
        {
            if (_prices == null) return;
            int start = (priceItemGrid.PageIndex - 1) * priceItemGrid.PageSize;
            int end = Math.Min(start + priceItemGrid.PageSize, _prices.Rows.Count);
            var rows = new List<Dictionary<string, PagedGridCell>>();
            for (int index = start; index < end; index++)
            {
                DataRow item = _prices.Rows[index];
                var row = new Dictionary<string, PagedGridCell>();
                foreach (PagedGridColumn column in priceItemGrid.Columns)
                {
                    object value = item[column.Key];
                    string text = value is decimal amount ? amount.ToString("#,##0.##") : Convert.ToString(value);
                    row.Add(column.Key, new PagedGridCell(text));
                }
                rows.Add(row);
            }
            priceItemGrid.SetRows(rows);
        }

        private string GetSelectedValue(C1.Win.C1Input.C1ComboBox comboBox)
        {
            string value = comboBox.Text.Trim();
            if (value == AllText)
            {
                return string.Empty;
            }

            return value;
        }

        private void SelectComboItem(C1.Win.C1Input.C1ComboBox comboBox, string selectedText)
        {
            string targetText = string.IsNullOrWhiteSpace(selectedText) ? AllText : selectedText.Trim();

            for (int i = 0; i < comboBox.Items.Count; i++)
            {
                object item = comboBox.Items[i];
                if (item != null && string.Equals(item.ToString(), targetText, StringComparison.Ordinal))
                {
                    comboBox.SelectedIndex = i;
                    return;
                }
            }

            comboBox.SelectedIndex = comboBox.Items.Count > 0 ? 0 : -1;
        }

    }
}
