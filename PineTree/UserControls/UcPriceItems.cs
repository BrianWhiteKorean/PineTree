using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.Classes;
using PineTree.Dialogs;

namespace PineTree.UserControls
{
    public partial class UcPriceItems : UserControl
    {
        private const string AllText = "[전체]";
        private const string CheckColumn = "Checked";
        private readonly HashSet<long> _checkedPriceItemSeqNos = new HashSet<long>();
        private bool _isInitializingCombo;
        private bool _isDeleting;
        private DataTable _priceItems;
        private int _categoryComboLoadVersion;
        private int _categoryNameComboLoadVersion;
        private int _priceItemsLoadVersion;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;


                return cp;
            }
        }

        public UcPriceItems()
        {
            InitializeComponent();
            cbCategoryName.DropDownStyle = C1.Win.C1Input.DropDownStyle.DropDownList;

            Load += UcPriceItems_Load;
            btnSelect.Click += btnSelect_Click;
            btnAdd.Click += async delegate { await OpenPriceItemDialogAsync(null); };
            btnEdit.Click += async delegate
            {
                long? seqNo = GetSelectedItemSeqNo();
                if (seqNo.HasValue) await OpenPriceItemDialogAsync(seqNo);
            };
            btnDelete.Click += btnDelete_Click;
            btnAdd.Enabled = true;
            btnEdit.Enabled = btnDelete.Enabled = false;
            Disposed += delegate { if (_priceItems != null) _priceItems.Dispose(); };
            InitializePriceItemGrid();
            tbPriceItemName.KeyDown += SearchTextBox_KeyDown;
            cbCategory.SelectedIndexChanged += cbCategory_SelectedIndexChanged;
            cbCategoryName.SelectedIndexChanged += delegate { if (!_isInitializingCombo) ++_priceItemsLoadVersion; };
            tbPriceItemName.TextChanged += delegate { ++_priceItemsLoadVersion; };
        }

        private async void UcPriceItems_Load(object sender, EventArgs e)
        {
            await LoadComboBoxesAsync();
            await LoadPriceItemsAsync();
        }

        private async void btnSelect_Click(object sender, EventArgs e)
        {
            await LoadPriceItemsAsync();
        }

        private async Task OpenPriceItemDialogAsync(long? seqNo)
        {
            if (_isDeleting) return;
            using (DialogPriceItem2 dialog = seqNo.HasValue ? new DialogPriceItem2(seqNo.Value) : new DialogPriceItem2())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }

            await LoadComboBoxesAsync();
            await LoadPriceItemsAsync();
        }

        private async void btnDelete_Click(object sender, EventArgs e)
        {
            if (_isDeleting) return;
            List<long> seqNos = GetPriceItemSeqNosToDelete();
            if (seqNos.Count == 0) return;

            if (MessageBox.Show(this, $"선택한 출력상품 {seqNos.Count}건을 영구 삭제하시겠습니까?", "출력상품 삭제",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            _isDeleting = true;
            ++_priceItemsLoadVersion;
            priceItemGrid.Enabled = false;
            UpdateActionButtons();
            try
            {
                await Task.Run(() => PriceItemRepository.DeletePineTreeItems(seqNos));
                if (IsDisposed || Disposing) return;

                var deletedSeqNos = new HashSet<long>(seqNos);
                for (int index = _priceItems.Rows.Count - 1; index >= 0; index--)
                {
                    if (deletedSeqNos.Contains(Convert.ToInt64(_priceItems.Rows[index]["SeqNo"])))
                        _priceItems.Rows.RemoveAt(index);
                }

                _checkedPriceItemSeqNos.ExceptWith(deletedSeqNos);
                RefreshPriceItemGrid(priceItemGrid.PageIndex);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, "출력상품을 삭제하지 못했습니다.\r\n" + ex.Message, "출력상품 삭제",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _isDeleting = false;
                if (!IsDisposed && !Disposing)
                {
                    priceItemGrid.Enabled = true;
                    UpdateActionButtons();
                }
            }
        }

        private List<long> GetPriceItemSeqNosToDelete()
        {
            if (_checkedPriceItemSeqNos.Count > 0) return new List<long>(_checkedPriceItemSeqNos);

            long? seqNo = GetSelectedItemSeqNo();
            return seqNo.HasValue ? new List<long> { seqNo.Value } : new List<long>();
        }

        private long? GetSelectedItemSeqNo()
        {
            int selectedRow = priceItemGrid.SelectedRowIndex;
            if (_priceItems == null || selectedRow < 0) return null;

            int index = (priceItemGrid.PageIndex - 1) * priceItemGrid.PageSize + selectedRow;
            return index < _priceItems.Rows.Count ? (long?)Convert.ToInt64(_priceItems.Rows[index]["SeqNo"]) : null;
        }

        private void PriceItemGrid_CellClicked(object sender, PagedGridCellClickEventArgs e)
        {
            if (e.ColumnKey != CheckColumn) return;

            long seqNo = Convert.ToInt64(e.Row["SeqNo"].Text);
            if (e.Row[CheckColumn].Checked)
                _checkedPriceItemSeqNos.Add(seqNo);
            else
                _checkedPriceItemSeqNos.Remove(seqNo);
            UpdateActionButtons();
        }

        private async void PriceItemGrid_CellDoubleClicked(object sender, PagedGridCellClickEventArgs e)
        {
            if (e.ColumnKey == CheckColumn) return;

            long seqNo = Convert.ToInt64(e.Row["SeqNo"].Text);
            await OpenPriceItemDialogAsync(seqNo);
        }

        private void UpdateActionButtons()
        {
            bool hasSelection = GetSelectedItemSeqNo().HasValue;
            btnAdd.Enabled = !_isDeleting;
            btnEdit.Enabled = !_isDeleting && hasSelection;
            btnDelete.Enabled = !_isDeleting && (_checkedPriceItemSeqNos.Count > 0 || hasSelection);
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
                    MessageBox.Show("품목분류를 불러오지 못했습니다.\r\n" + ex.Message, "상품관리", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task LoadComboBoxesAsync()
        {
            try
            {
                string selectedCategory = cbCategory.Text;
                string selectedCategoryName = cbCategoryName.Text;
                _isInitializingCombo = true;
                await LoadCategoryComboAsync(selectedCategory, selectedCategoryName);
            }
            catch (Exception ex)
            {
                MessageBox.Show("조회조건을 불러오지 못했습니다.\r\n" + ex.Message, "상품관리", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _isInitializingCombo = false;
            }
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
            cbCategory.Enabled = cbCategoryName.Enabled = btnSelect.Enabled = false;
            BindFilterCombo(cbCategory, null, "PriceCategory", AllText);
            BindFilterCombo(cbCategoryName, null, "CategoryName", AllText);
            try
            {
                DataTable categories = await Task.Run(PriceItemRepository.GetPineTreePriceCategories);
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
            string priceCategory = GetSelectedValue(cbCategory);
            cbCategoryName.Enabled = btnSelect.Enabled = false;
            BindFilterCombo(cbCategoryName, null, "CategoryName", AllText);
            try
            {
                DataTable categoryNames = await Task.Run(() => PriceItemRepository.GetPineTreeCategoryNames(priceCategory));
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
            if (IsDisposed || Disposing || _isDeleting || !btnSelect.Enabled) return;
            int version = ++_priceItemsLoadVersion;
            try
            {
                string priceCategory = GetSelectedValue(cbCategory);
                string categoryName = GetSelectedValue(cbCategoryName);
                string priceItemName = tbPriceItemName.Text;
                DataTable priceItems = await Task.Run(() => PriceItemRepository.GetPineTreeItems(
                    priceCategory,
                    categoryName,
                    priceItemName));

                if (IsDisposed || Disposing || version != _priceItemsLoadVersion)
                {
                    priceItems.Dispose();
                    return;
                }

                BindPriceItems(priceItems);
            }
            catch (Exception ex)
            {
                MessageBox.Show("상품정보를 조회하지 못했습니다.\r\n" + ex.Message, "조회 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void InitializePriceItemGrid()
        {
            priceItemGrid.PageSize = Math.Max(1, (priceItemGrid.Height - 36 - 52) / 41);
            priceItemGrid.Columns.Add(new PagedGridColumn(CheckColumn, string.Empty, 36, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("No", "번호", 40, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceCategory", "카테고리", 80, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("CategoryName", "품목분류", 120, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceItemName", "품목명", 286, ContentAlignment.MiddleLeft));
            priceItemGrid.Columns.Add(new PagedGridColumn("ItemCode", "품목코드", 190, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("SpecText", "규격", 220, ContentAlignment.MiddleLeft));
            priceItemGrid.Columns.Add(new PagedGridColumn("UnitName", "단위", 60, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("BillingBasis", "과금기준", 75, ContentAlignment.MiddleCenter));
            priceItemGrid.Columns.Add(new PagedGridColumn("Remark", "비고", 326, ContentAlignment.MiddleLeft));
            priceItemGrid.PageChanged += delegate { BindPriceItemPage(); };
            priceItemGrid.CellClicked += PriceItemGrid_CellClicked;
            priceItemGrid.CellDoubleClicked += PriceItemGrid_CellDoubleClicked;
            priceItemGrid.SelectionChanged += delegate { UpdateActionButtons(); };
            priceItemGrid.Resize += delegate
            {
                priceItemGrid.PageSize = Math.Max(1, (priceItemGrid.Height - 36 - 52) / 41);
                priceItemGrid.PageIndex = priceItemGrid.PageIndex;
                BindPriceItemPage();
            };
        }

        private void BindPriceItems(DataTable priceItems, int pageIndex = 1)
        {
            if (_priceItems != null) _priceItems.Dispose();
            _priceItems = priceItems;
            _checkedPriceItemSeqNos.Clear();
            RefreshPriceItemGrid(pageIndex);
        }

        private void RefreshPriceItemGrid(int pageIndex)
        {
            priceItemGrid.TotalCount = _priceItems.Rows.Count;
            priceItemGrid.PageIndex = pageIndex;
            priceItemGrid.TotalText = string.Format("전체 {0:#,##0}건", _priceItems.Rows.Count);
            BindPriceItemPage();
            UpdateActionButtons();
        }

        private void BindPriceItemPage()
        {
            List<Dictionary<string, PagedGridCell>> rows = new List<Dictionary<string, PagedGridCell>>();
            if (_priceItems != null)
            {
                int startIndex = (priceItemGrid.PageIndex - 1) * priceItemGrid.PageSize;
                int endIndex = Math.Min(startIndex + priceItemGrid.PageSize, _priceItems.Rows.Count);
                for (int index = startIndex; index < endIndex; index++)
                {
                    DataRow priceItem = _priceItems.Rows[index];
                    long seqNo = Convert.ToInt64(priceItem["SeqNo"]);
                    var row = new Dictionary<string, PagedGridCell>
                    {
                        { "SeqNo", new PagedGridCell(seqNo.ToString()) },
                        { CheckColumn, new PagedGridCell(string.Empty)
                            { CellType = PagedGridCellType.CheckBox, Checked = _checkedPriceItemSeqNos.Contains(seqNo) } },
                        { "No", new PagedGridCell((index + 1).ToString()) }
                    };
                    foreach (PagedGridColumn column in priceItemGrid.Columns)
                    {
                        if (column.Key != "No" && column.Key != CheckColumn)
                            row.Add(column.Key, new PagedGridCell(Convert.ToString(priceItem[column.Key])));
                    }
                    rows.Add(row);
                }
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
