using C1.Win.C1FlexGrid;
using PineTree.Classes;
using PineTree.UserControlsOrder;
using PineTree.Dialogs;
using PineTree.PdfEngine;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

namespace PineTree.UserControls
{
    public partial class UcOrderDesignPad : UserControl
    {
        private DialogMode m_DialogMode = DialogMode.New;
        private long m_orderId = -1;
        private bool m_isInitializing;
        private bool m_orderCombosPending;
        private bool m_loadingOrderCombos;
        private Task<DataTable> m_prefetchedOrderCombos;
        private Dictionary<string, decimal> m_deliveryFees;
        private bool m_isSaving;
        private bool m_isLoadingOrderItems;
        private string m_sSelectedCustCode;
        private OrderShippingDetails m_shippingDetails;
        private string m_productionStatus = OrderProductionStatusHelper.ToDbText(OrderProductionStatus.New);
        private DataTable m_orderItems;
        private string m_orderEditorCategory;
        private UserControl m_orderEditor;
        private Dictionary<DataRow, UserControl> m_orderItemEditors;
        private UserControl m_defaultOrderEditor;
        private Dictionary<string, UserControl> m_materialEditors;
        private Dictionary<string, DataRow> m_materialRows;
        private OrderSourceDocument m_sourceDocument;
        private OrderSourcePreview m_sourcePreview;
        private CancellationTokenSource m_sourceResize;
        private bool m_loadingProductSelection;
        private int m_priceCategoryRequestVersion;
        private int m_categoryRequestVersion;
        private int m_itemRequestVersion;
        private int? m_selectedEquipmentId;

        public event EventHandler OrderSaved;
        public event EventHandler CancelRequested;

        public bool OrderFound { get; private set; } = true;
        internal bool IsSavingOrder => m_isSaving;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;


                return cp;
            }
        }

        public UcOrderDesignPad() : this(loadOrderCombosOnDisplay: false) { }

        internal UcOrderDesignPad(bool loadOrderCombosOnDisplay, Task<DataTable> prefetchedOrderCombos = null)
        {
            InitializeComponent();
            ApplyDesignPadVisualStyle();
            InitializeOrderPricing();
            tbOrderNo.Text = "저장 시 자동 할당됩니다";
            InitOrderItemTable();
            InitOrderEditor();
            InitPreviewEvent();
            if (loadOrderCombosOnDisplay)
            {
                m_orderCombosPending = true;
                m_prefetchedOrderCombos = prefetchedOrderCombos;
                SetOrderComboActionsEnabled(false);
                VisibleChanged += OrderCombos_VisibleChanged;
            }
            else
            {
                InitOrderCombos();
            }

            dtmOrder.Value = dtmDelivery.Value = DateTime.Today;
            CaptureCleanDraft();
        }

        public UcOrderDesignPad(long seqNo)
        {
            InitializeComponent();
            ApplyDesignPadVisualStyle();
            InitializeOrderPricing();
            tbOrderNo.Text = "저장 시 자동 할당됩니다";
            InitOrderItemTable();
            InitOrderEditor();
            InitPreviewEvent();
            InitOrderCombos();

            m_orderId = seqNo;
            inputGroupHeader1.Text = "주문 수정";
            m_DialogMode = DialogMode.Edit;
            LoadOrder();
            CaptureCleanDraft();
        }

        private void ApplyDesignPadVisualStyle()
        {
            c1SplitContainer1.UseParentVisualStyle = false;
            c1SplitContainer1.VisualStyle = C1.Win.C1SplitContainer.VisualStyle.Office2010Black;
        }

        private static void InheritDesignPadVisualStyle(Control control)
        {
            var splitContainer = control as C1.Win.C1SplitContainer.C1SplitContainer;
            if (splitContainer != null) splitContainer.UseParentVisualStyle = true;
            foreach (Control child in control.Controls) InheritDesignPadVisualStyle(child);
        }

        public void ResetNewOrder()
        {
            m_isInitializing = true;
            m_isLoadingOrderItems = true;
            try
            {
                panelEdit.Controls.Clear();
                DisposeOrderEditors();
                m_orderEditor = null;
                m_defaultOrderEditor = null;
                m_orderEditorCategory = null;
                m_orderItems.Clear();
                if (m_sourceDocument != null) m_sourceDocument.Reset();
                m_DialogMode = DialogMode.New;
                m_linkedOrderId = null;
                m_linkedDueAt = null;
                SetLinkedHeaderLocked(false);
                m_orderId = -1;
                m_savedSourcePreview = null;
                OrderFound = true;
                m_sSelectedCustCode = null;
                m_productionStatus = OrderProductionStatusHelper.ToDbText(OrderProductionStatus.New);
                if (!m_orderCombosPending) inputGroupHeader1.Text = "주문 등록";
                tbOrderNo.Text = "저장 시 자동 할당됩니다";
                tbOrderName.Text = string.Empty;
                tbCustName.Text = tbCustCode.Text = tbRemark.Text = tbSpec.Text = string.Empty;
                ApplyShippingDetails(null);
                tbDeliveryFee.Value = 0;
                dtmOrder.Value = dtmDelivery.Value = DateTime.Today;
                cbChannel.SelectedIndex = cbChannel.Items.Count > 0 ? 0 : -1;
                cbDeliveryType.SelectedIndex = cbDeliveryType.Items.Count > 0 ? 0 : -1;
            }
            finally
            {
                m_isLoadingOrderItems = false;
                m_isInitializing = false;
            }
            ApplySelectedDeliveryFee();
            ResetOrderPricing();
            UpdateOrderItemTotals();
            UpdateSelectedOrderEditor();
            CaptureCleanDraft();
        }

        private void InitOrderCombos()
        {
            using (DataTable items = CommonCodeRepository.GetOrderEntryItems())
                LoadOrderCombos(items);
            ApplySelectedDeliveryFee();
        }

        private async void OrderCombos_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible) await PrepareOrderCombosAsync();
        }

        private async Task PrepareOrderCombosAsync()
        {
            if (!m_orderCombosPending || m_loadingOrderCombos) return;

            m_loadingOrderCombos = true;
            inputGroupHeader1.Text = "주문 등록 · 주문채널과 배송방법 불러오는 중…";
            inputGroupHeader1.ToolTipText = string.Empty;
            try
            {
                Task<DataTable> prefetched = m_prefetchedOrderCombos;
                m_prefetchedOrderCombos = null;
                DataTable items = prefetched == null ? null : await prefetched;
                if (items == null && !IsDisposed && !Disposing)
                    items = await Task.Run(CommonCodeRepository.GetOrderEntryItems);
                using (items)
                {
                    if (IsDisposed || Disposing) return;
                    LoadOrderCombos(items);
                }

                inputGroupHeader1.Text = "주문 등록";
                SetOrderComboActionsEnabled(true);
                ApplySelectedDeliveryFee();
                m_initialOrderComboInputs = CaptureOrderComboInputs();
                m_orderCombosPending = false;
                VisibleChanged -= OrderCombos_VisibleChanged;
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing) return;
                inputGroupHeader1.Text = "주문 등록 · 조회 실패 (디자인 모드 재진입 시 재시도)";
                inputGroupHeader1.ToolTipText = ex.Message;
            }
            finally
            {
                m_loadingOrderCombos = false;
            }
        }

        private void SetOrderComboActionsEnabled(bool enabled)
        {
            cbChannel.Enabled = cbDeliveryType.Enabled = tbDeliveryFee.Enabled = enabled;
            inputButton1.Enabled = btnSave.Enabled = btnWorkOrder.Enabled = enabled;
        }

        private void LoadOrderCombos(DataTable items)
        {
            m_isInitializing = true;
            try
            {
                LoadTextCombo(cbChannel, items.Select("GroupName = '주문채널'", "SeqNo"));
                LoadTextCombo(cbDeliveryType, items.Select("GroupName = '배송방법'", "SeqNo"));
            }
            finally
            {
                m_isInitializing = false;
            }
        }

        private void LoadTextCombo(C1.Win.C1InputPanel.InputComboBox comboBox, DataRow[] source)
        {
            comboBox.Items.Clear();
            bool delivery = ReferenceEquals(comboBox, cbDeliveryType);
            if (delivery) m_deliveryFees = new Dictionary<string, decimal>(StringComparer.Ordinal);

            foreach (DataRow row in source)
            {
                string text = row["ItemName"].ToString().Trim();
                if (!string.IsNullOrWhiteSpace(text) && !comboBox.Items.ContainsText(text))
                {
                    comboBox.Items.AddText(text);
                    if (delivery)
                    {
                        decimal fee;
                        string value = row.Table.Columns.Contains("ItemValue") ? Convert.ToString(row["ItemValue"]) : string.Empty;
                        m_deliveryFees[text] = decimal.TryParse(value, System.Globalization.NumberStyles.Number,
                            System.Globalization.CultureInfo.InvariantCulture, out fee) && fee >= 0m ? fee : 0m;
                    }
                }
            }

            comboBox.SelectedIndex = comboBox.Items.Count > 0 ? 0 : -1;
        }

        private void ApplySelectedDeliveryFee()
        {
            if (m_isInitializing || !cbDeliveryType.Enabled) return;
            decimal fee;
            tbDeliveryFee.Value = m_deliveryFees != null && m_deliveryFees.TryGetValue(cbDeliveryType.Text.Trim(), out fee) ? fee : 0m;
        }

        private void SelectComboText(C1.Win.C1InputPanel.InputComboBox comboBox, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            if (!comboBox.Items.ContainsText(text))
            {
                comboBox.Items.AddText(text);
            }

            comboBox.Text = text;
        }

        private void InitPreviewEvent()
        {
            btn90CW.Click += delegate { TransformCurrentSource(90, false); };
            btn90CCW.Click += delegate { TransformCurrentSource(-90, false); };
            btnFlip.Click += delegate { TransformCurrentSource(0, true); };
            btnResize.Click += ResizeCurrentSource;
            UpdateSourceTransformButtons();
            btnSave.Click += btnSave_Click;
            btnWorkOrder.Click += btnWorkOrder_Click;
            btnCancel.Click += btnCancel_Click;
            btnCustList.Click += btnCustList_Click;
            cbDeliveryType.SelectedIndexChanged += delegate { ApplySelectedDeliveryFee(); };
            inputButton1.Click += LinkExistingOrder_Click;
            btnAdd.Click += btnAdd_Click;
            c1Button2.Click += btnRemove_Click;
            FGrid1.DoubleClick += FGrid1_DoubleClick;
            FGrid1.AfterEdit += delegate(object sender, RowColEventArgs e) {
                if (e.Col != FGrid1.Cols["Qty"].Index) return;
                DataRow row = GetAccessoryRow(e.Row);
                if (row == null) return;
                row["Qty"] = Math.Max(0m, Math.Round(GetDecimal(FGrid1[e.Row, e.Col]), 0, MidpointRounding.AwayFromZero));
                CalculateAccessoryAmounts(row);
                UpdateOrderItemTotals();
            };

            tbCustName.TextChanged += delegate
            {
                if (m_isInitializing)
                {
                    return;
                }

                m_sSelectedCustCode = null;
                tbCustCode.Text = string.Empty;
            };
            tbCustName.TextBox.KeyDown += tbCustName_KeyDown;
            tbCustName.TextBox.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e) {
                // Search before normal forward-Tab navigation; Shift+Tab still moves back.
                if (e.KeyData == Keys.Tab) ApplyCustomerByCustNameSearch();
            };
        }

        private void InitOrderEditor()
        {
            m_materialEditors = new Dictionary<string, UserControl>();
            m_materialRows = new Dictionary<string, DataRow>();
            m_orderItemEditors = new Dictionary<DataRow, UserControl>();
            m_sourceDocument = new OrderSourceDocument();
            m_sourcePreview = new OrderSourcePreview(panelPreview, pictureBox1, panelCanvas, tbFileInfo);
            m_sourcePreview.Bind(m_sourceDocument);
            m_sourceDocument.Changed += delegate {
                UpdateSourceTransformButtons();
                UpdateOrderPriceSummary(false);
            };
            cbCategory.DropDownStyle = C1.Win.C1InputPanel.InputComboBoxStyle.DropDownList;
            cbCategoryName.DropDownStyle = C1.Win.C1InputPanel.InputComboBoxStyle.DropDownList;
            cbItem.DropDownStyle = C1.Win.C1InputPanel.InputComboBoxStyle.DropDownList;
            BindProductCombo(cbCategory, null, "PriceCategory");
            BindProductCombo(cbCategoryName, null, "CategoryName");
            BindProductCombo(cbItem, null, "PriceItemName");
            foreach (var radio in new[] { rbEquipment1, rbEquipment2 })
                radio.CheckedChanged += EquipmentRadio_CheckedChanged;
            cbCategory.SelectedIndexChanged += PriceCategory_SelectedIndexChanged;
            cbCategoryName.SelectedIndexChanged += CategoryName_SelectedIndexChanged;
            cbItem.SelectedIndexChanged += async delegate {
                UpdateSpecEnabled();
                if (!m_loadingProductSelection && !m_isInitializing) await ReloadSelectedProductPriceAsync();
            };
            Load += async delegate
            {
                if (cbCategory.Items.Count == 0 && !string.IsNullOrEmpty(GetSelectedEquipmentName()))
                    await ReloadPriceCategoriesAsync();
            };
            Disposed += delegate
            {
                ++m_priceCategoryRequestVersion;
                ++m_categoryRequestVersion;
                ++m_itemRequestVersion;
                m_sourceResize?.Cancel();
                m_sourcePreview.Dispose();
                DisposeOrderEditors();
                m_sourceDocument.Dispose();
            };
            UpdateSelectedOrderEditor();
        }

        private void UpdateSelectedOrderEditor()
        {
            if (m_orderItemEditors == null || m_isLoadingOrderItems) return;
            string category = cbCategoryName.SelectedIndex >= 0 ? cbCategoryName.Text.Trim() : null;
            string editorKey = OrderItemEditorFactory.GetEditorKey(GetSelectedPriceCategory(), category);
            UserControl editor = null;
            if (editorKey != null)
            {
                if (!m_materialEditors.TryGetValue(editorKey, out editor) || editor.IsDisposed)
                {
                    editor = OrderItemEditorFactory.Create(editorKey);
                    ((IOrderSourceEditor)editor).AttachSourceDocument(m_sourceDocument);
                    m_materialEditors[editorKey] = editor;
                    var sourceEditor = (IOrderSourceEditor)editor;
                    sourceEditor.SourceViewChanged += delegate {
                        if (ReferenceEquals(m_orderEditor, editor)) UpdateSourceTransformPreview();
                    };
                    var materialEditor = (IOrderItemEditor)editor;
                    materialEditor.OrderValuesChanged += delegate
                    {
                        DataRow row;
                        if (m_materialRows.TryGetValue(editorKey, out row)) UpdateBannerOrderValues(row, materialEditor);
                        if (ReferenceEquals(m_orderEditor, editor)) UpdateOrderPriceSummary(true);
                    };
                }
            }
            if (m_orderEditor == editor) { UpdateOrderPriceSummary(true); UpdateSourceTransformPreview(); return; }
            panelEdit.SuspendLayout();
            try
            {
                panelEdit.Controls.Clear();
                m_orderEditor = editor;
                m_orderEditorCategory = category;
                if (editor != null)
                {
                    editor.Dock = DockStyle.Fill;
                    panelEdit.Controls.Add(editor);
                    InheritDesignPadVisualStyle(editor);
                }
            }
            finally { panelEdit.ResumeLayout(true); }
            UpdateOrderPriceSummary(true);
            UpdateSourceTransformPreview();
        }

        private void UpdateSourceTransformButtons()
        {
            var editor = m_orderEditor as IOrderSourceEditor;
            bool ready = editor != null && m_sourceDocument != null && m_sourceDocument.CurrentImage != null
                && !editor.IsProcessing && !m_sourceDocument.OutputBusy && !m_sourceDocument.IsPreviewBusy;
            btn90CW.Enabled = btn90CCW.Enabled = btnFlip.Enabled = ready;
            btnResize.Enabled = CanResizeSource();
        }

        private bool CanResizeSource()
        {
            return m_sourceResize == null && m_sourceDocument != null && !m_sourceDocument.UseSavedPreviewsOnly
                && !m_sourceDocument.OutputBusy && !m_sourceDocument.IsPreviewBusy
                && m_sourceDocument.CurrentImage != null && HasResizeDetails(m_sourceDocument.CurrentPage?.Details)
                && File.Exists(m_sourceDocument.FilePath);
        }

        // Keep the embedded PDF engine out of the JIT path for an empty design pad.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HasResizeDetails(object details)
        {
            return details is OrderDocumentResult;
        }

        private async void ResizeCurrentSource(object sender, EventArgs e)
        {
            if (!CanResizeSource()) return;
            var document = m_sourceDocument;
            var info = (OrderDocumentResult)document.CurrentPage.Details;
            string source = document.FilePath;
            string reference = document.ResizeOriginalPath ?? document.ReferencePath ?? source;
            int page = document.WorkingPage;
            int revision = document.Revision;
            bool usePixels = info.PixelWidth > 0 && info.PixelHeight > 0;
            string extension = usePixels ? Path.GetExtension(source).ToLowerInvariant() : ".pdf";
            bool wasEnabled = Enabled;
            bool wasWaitCursor = UseWaitCursor;
            bool applied = false;
            try
            {
                using (var resize = new DialogResize(usePixels ? info.PixelWidth : info.SourceWidthMm * info.SourceUserUnit,
                    usePixels ? info.PixelHeight : info.SourceHeightMm * info.SourceUserUnit, usePixels, document.PageCount))
                {
                    if (resize.ShowDialog(this) != DialogResult.OK || revision != document.Revision
                        || page != document.WorkingPage || !CanResizeSource()) return;
                    m_sourceResize = new CancellationTokenSource();
                    Enabled = false;
                    UseWaitCursor = true;
                    string workingName = Path.GetFileNameWithoutExtension(reference) + "_크기조정" + extension;
                    string workingPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "PineTree", "ResizedOrderSources", Guid.NewGuid().ToString("N"), workingName);
                    applied = await document.ResizeWorkingSourceAsync(workingPath, resize.ScaleX, resize.ScaleY, m_sourceResize.Token);
                }

                if (IsDisposed || Disposing) return;
                Enabled = wasEnabled;
                UseWaitCursor = wasWaitCursor;
                if (!applied)
                {
                    MessageBox.Show(this, "크기를 조정한 파일을 주문 미리보기에 불러오지 못했습니다.", "원본 크기조정",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string savedPath = await OfferResizedCopyAsync(document, reference, m_sourceResize.Token);
                if (savedPath != null && !IsDisposed && !Disposing)
                {
                    Enabled = wasEnabled;
                    UseWaitCursor = wasWaitCursor;
                    MessageBox.Show(this, "변경된 파일을 저장했습니다." + Environment.NewLine + savedPath,
                        "원본 크기조정", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    string message = applied ? "별도 파일을 저장하지 못했습니다." + Environment.NewLine + ex.Message : ex.Message;
                    MessageBox.Show(this, message, "원본 크기조정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                if (m_sourceResize != null)
                {
                    m_sourceResize.Dispose();
                    m_sourceResize = null;
                    if (!IsDisposed && !Disposing)
                    {
                        UseWaitCursor = wasWaitCursor;
                        Enabled = wasEnabled;
                        UpdateSourceTransformButtons();
                    }
                }
            }
        }

        private async Task<string> OfferResizedCopyAsync(OrderSourceDocument document, string original, CancellationToken token)
        {
            const string title = "원본 크기조정";
            string source = document.FilePath;
            int revision = document.Revision;
            if (MessageBox.Show(this, "원본 크기 조정을 완료했습니다.\r\n\r\n변경된 내용을 다른 이름으로 저장할까요?",
                title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return null;

            string extension = Path.GetExtension(source);
            using (var save = new SaveFileDialog
            {
                Title = "크기를 조정한 원본 저장",
                Filter = extension.Substring(1).ToUpperInvariant() + " 파일|*" + extension,
                DefaultExt = extension.Substring(1),
                RestoreDirectory = true,
                FileName = Path.GetFileName(source)
            })
            {
                save.FileOk += delegate(object sender, System.ComponentModel.CancelEventArgs e)
                {
                    string destination = Path.GetFullPath(save.FileName);
                    if (string.Equals(destination, Path.GetFullPath(original), StringComparison.OrdinalIgnoreCase)
                        || string.Equals(destination, Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
                    {
                        e.Cancel = true;
                        MessageBox.Show(this, "원본파일과 다른 이름으로 저장해주세요.", title,
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };
                if (save.ShowDialog(this) != DialogResult.OK || revision != document.Revision) return null;
                Enabled = false;
                UseWaitCursor = true;
                document.OutputBusy = true;
                try { return await OrderDocumentService.SaveCopyAsync(source, save.FileName, token); }
                finally { document.OutputBusy = false; }
            }
        }

        private void UpdateSourceTransformPreview()
        {
            var editor = m_orderEditor as IOrderSourceEditor;
            if (m_sourcePreview != null)
                m_sourcePreview.SetTransform(editor == null ? 0 : editor.SourceRotationDegreesClockwise,
                    editor != null && editor.SourceFlipHorizontal);
            UpdateSourceTransformButtons();
        }

        private void TransformCurrentSource(int clockwiseDegrees, bool flip)
        {
            UpdateSourceTransformButtons();
            if (!btn90CW.Enabled) return;
            var editor = (IOrderSourceEditor)m_orderEditor;
            if (flip) editor.FlipSourceHorizontally();
            else editor.RotateSource(clockwiseDegrees);
            UpdateSourceTransformPreview();
        }

        private string GetSelectedPriceCategory()
        {
            return cbCategory.SelectedIndex >= 0 ? cbCategory.Text.Trim() : null;
        }

        private string GetSelectedEquipmentName()
        {
            var radio = rbEquipment1.Checked ? rbEquipment1 : rbEquipment2.Checked ? rbEquipment2 : null;
            return radio == null ? null : radio.Text.Replace("&&", "&").Trim();
        }

        private async void EquipmentRadio_CheckedChanged(object sender, EventArgs e)
        {
            if (m_loadingProductSelection) return;
            var radio = sender as C1.Win.C1InputPanel.InputRadioButton;
            if (radio == null || !radio.Checked) return;
            await ReloadPriceCategoriesAsync();
        }

        private async void PriceCategory_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (m_loadingProductSelection) return;
            await ReloadCategoryNamesAsync();
        }

        private async Task ReloadPriceCategoriesAsync()
        {
            int version = ++m_priceCategoryRequestVersion;
            ++m_categoryRequestVersion;
            ++m_itemRequestVersion;
            m_selectedEquipmentId = null;
            string equipmentName = GetSelectedEquipmentName();
            BindProductCombo(cbCategory, null, "PriceCategory");
            BindProductCombo(cbCategoryName, null, "CategoryName");
            BindProductCombo(cbItem, null, "PriceItemName");
            UpdateSelectedOrderEditor();
            if (string.IsNullOrEmpty(equipmentName)) return;
            try
            {
                int? equipmentId = await Task.Run(() =>
                {
                    using (DataTable equipment = PriceItemRepository.GetEquipment())
                        foreach (DataRow row in equipment.Rows)
                            if (string.Equals(Convert.ToString(row["EquipmentName"]).Trim(), equipmentName, StringComparison.Ordinal))
                                return (int?)Convert.ToInt32(row["EquipmentId"]);
                    return null;
                });
                if (IsDisposed || Disposing || version != m_priceCategoryRequestVersion) return;
                if (!equipmentId.HasValue)
                    throw new InvalidOperationException("선택한 장비가 활성 장비 목록에 등록되어 있지 않습니다: " + equipmentName);
                using (DataTable categories = await Task.Run(() => PriceItemRepository.GetDesignPadPriceCategories(equipmentId.Value)))
                {
                    if (IsDisposed || Disposing || version != m_priceCategoryRequestVersion) return;
                    m_selectedEquipmentId = equipmentId;
                    BindProductCombo(cbCategory, categories, "PriceCategory");
                }
                await ReloadCategoryNamesAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && version == m_priceCategoryRequestVersion)
                    MessageBox.Show(this, "장비별 카테고리를 조회하지 못했습니다.\r\n" + ex.Message, "제품 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async void CategoryName_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (m_loadingProductSelection) return;
            UpdateSelectedOrderEditor();
            await ReloadItemNamesAsync();
        }

        private async Task ReloadCategoryNamesAsync()
        {
            int version = ++m_categoryRequestVersion;
            ++m_itemRequestVersion;
            int? equipmentId = m_selectedEquipmentId;
            string priceCategory = GetSelectedPriceCategory();
            BindProductCombo(cbCategoryName, null, "CategoryName");
            BindProductCombo(cbItem, null, "PriceItemName");
            UpdateSelectedOrderEditor();
            if (!equipmentId.HasValue || string.IsNullOrEmpty(priceCategory)) return;
            try
            {
                using (DataTable categories = await Task.Run(() => PriceItemRepository.GetDesignPadCategoryNames(priceCategory, equipmentId.Value)))
                {
                    if (IsDisposed || Disposing || version != m_categoryRequestVersion) return;
                    BindProductCombo(cbCategoryName, categories, "CategoryName");
                }
                UpdateSelectedOrderEditor();
                await ReloadItemNamesAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && version == m_categoryRequestVersion)
                    MessageBox.Show(this, "제품 분류를 조회하지 못했습니다.\r\n" + ex.Message, "제품 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task ReloadItemNamesAsync()
        {
            int version = ++m_itemRequestVersion;
            int? equipmentId = m_selectedEquipmentId;
            string priceCategory = GetSelectedPriceCategory();
            string categoryName = cbCategoryName.SelectedIndex >= 0 ? cbCategoryName.Text.Trim() : null;
            BindProductCombo(cbItem, null, "PriceItemName");
            if (!equipmentId.HasValue || string.IsNullOrEmpty(priceCategory) || string.IsNullOrEmpty(categoryName)) return;
            try
            {
                using (DataTable items = await Task.Run(() => PriceItemRepository.GetDesignPadPriceItemNames(priceCategory, categoryName, equipmentId.Value)))
                {
                    if (IsDisposed || Disposing || version != m_itemRequestVersion) return;
                    BindProductCombo(cbItem, items, "PriceItemName");
                }
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && version == m_itemRequestVersion)
                    MessageBox.Show(this, "품목 목록을 조회하지 못했습니다.\r\n" + ex.Message, "제품 선택", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateSpecEnabled()
        {
            tbSpec.Enabled = true;
            tbSpec.ReadOnly = true;
        }

        private void BindProductCombo(C1.Win.C1InputPanel.InputComboBox combo, DataTable source, string columnName)
        {
            bool wasLoading = m_loadingProductSelection;
            m_loadingProductSelection = true;
            try
            {
                combo.Items.Clear();
                bool isItemCombo = ReferenceEquals(combo, cbItem);
                if (isItemCombo) combo.Items.AddText("[선택]");
                if (source != null)
                    foreach (DataRow row in source.Rows)
                    {
                        string text = Convert.ToString(row[columnName]).Trim();
                        if (!string.IsNullOrEmpty(text) && !combo.Items.ContainsText(text)) combo.Items.AddText(text);
                    }
                combo.SelectedIndex = combo.Items.Count > 0 ? 0 : -1;
                combo.Enabled = combo.Items.Count > (isItemCombo ? 1 : 0);
                if (isItemCombo) { UpdateSpecEnabled(); InvalidateSelectedProductPrice(); }
            }
            finally { m_loadingProductSelection = wasLoading; }
        }

        // Explicitly adding a product attaches the current material draft to that row.
        // Merely moving the grid selection never changes or replaces the material editor.
        private void BindMaterialRow(DataRow row)
        {
            string priceCategory = Convert.ToString(row["PriceCategory"]).Trim();
            string category = Convert.ToString(row["CategoryName"]).Trim();
            string editorKey = OrderItemEditorFactory.GetEditorKey(priceCategory, category);
            UserControl control;
            if (editorKey == null || !m_materialEditors.TryGetValue(editorKey, out control) || control.IsDisposed) return;
            DataRow previous;
            if (m_materialRows.TryGetValue(editorKey, out previous) && previous != row)
            {
                if (previous.RowState != DataRowState.Detached && previous.RowState != DataRowState.Deleted)
                    previous["EditorStateJson"] = ((IOrderItemEditor)control).CaptureEditorState().ToJson();
                m_orderItemEditors.Remove(previous);
            }
            m_materialRows[editorKey] = row;
            m_orderItemEditors[row] = control;
            UpdateBannerOrderValues(row, (IOrderItemEditor)control);
        }

        private void UpdateBannerOrderValues(DataRow row, IOrderItemEditor editor)
        {
            if (IsDisposed || row.RowState == DataRowState.Detached || row.RowState == DataRowState.Deleted) return;
            row["WidthMm"] = editor.WidthMm;
            row["HeightMm"] = editor.HeightMm;
            row["Qty"] = editor.Quantity;
            row["AreaQty"] = editor.AreaQuantity;
            row["SpecText"] = OrderDesignPadState.FormatSpecification(editor.WidthMm, editor.HeightMm, editor.Quantity);
            string unit = row["UnitName"].ToString().Trim();
            bool byArea = string.Equals(row["BillingBasis"].ToString().Trim(), "면적", StringComparison.Ordinal)
                || unit == "회배" || unit == "회베" || unit == "㎡" || unit == "m²" || unit == "m2";
            decimal billingQty = byArea && editor.WidthMm > 0 && editor.HeightMm > 0 ? editor.AreaQuantity : editor.Quantity;
            decimal supply = Math.Round(GetDecimal(row["UnitPrice"]) * billingQty, 0, MidpointRounding.AwayFromZero);
            decimal vat = Math.Round(supply * .1m, 0, MidpointRounding.AwayFromZero);
            row["SupplyAmount"] = supply;
            row["VatAmount"] = vat;
            row["TotalAmount"] = supply + vat;
            UpdateOrderItemTotals();
            FGrid1.Refresh();
        }

        private void RemoveDeletedOrderEditors()
        {
            if (m_orderItemEditors == null) return;
            foreach (DataRow row in new List<DataRow>(m_orderItemEditors.Keys))
            {
                if (row.RowState != DataRowState.Detached && row.RowState != DataRowState.Deleted) continue;
                foreach (string category in new List<string>(m_materialRows.Keys))
                    if (m_materialRows[category] == row) m_materialRows.Remove(category);
                m_orderItemEditors.Remove(row);
            }
        }

        private void DisposeOrderEditors()
        {
            if (m_orderItemEditors != null)
            {
                foreach (UserControl editor in m_orderItemEditors.Values) editor.Dispose();
                m_orderItemEditors.Clear();
            }
            if (m_defaultOrderEditor != null) m_defaultOrderEditor.Dispose();
            foreach (var editor in m_materialEditors.Values) editor.Dispose();
            m_materialEditors.Clear(); m_materialRows.Clear();
        }

        private void InitOrderItemTable()
        {
            m_orderItems = new DataTable();
            m_orderItems.Columns.Add("LineNo", typeof(int));
            m_orderItems.Columns.Add("PriceCategory", typeof(string));
            m_orderItems.Columns.Add("CategoryName", typeof(string));
            m_orderItems.Columns.Add("ApplyFrom", typeof(DateTime));
            m_orderItems.Columns.Add("OrderItemId", typeof(long));
            m_orderItems.Columns.Add("PriceItemSeqNo", typeof(long));
            m_orderItems.Columns.Add("PriceItemPriceId", typeof(long));
            m_orderItems.Columns.Add("ItemCode", typeof(string));
            m_orderItems.Columns.Add("ItemName", typeof(string));
            m_orderItems.Columns.Add("CustomName", typeof(string));
            m_orderItems.Columns.Add("OrderName", typeof(string));
            m_orderItems.Columns.Add("SpecText", typeof(string));
            m_orderItems.Columns.Add("UnitName", typeof(string));
            m_orderItems.Columns.Add("BillingBasis", typeof(string));
            m_orderItems.Columns.Add("PriceName", typeof(string));
            m_orderItems.Columns.Add("WidthMm", typeof(decimal));
            m_orderItems.Columns.Add("HeightMm", typeof(decimal));
            m_orderItems.Columns.Add("Qty", typeof(decimal));
            m_orderItems.Columns.Add("AreaQty", typeof(decimal));
            m_orderItems.Columns.Add("UnitPrice", typeof(decimal));
            m_orderItems.Columns.Add("SupplyAmount", typeof(decimal));
            m_orderItems.Columns.Add("VatAmount", typeof(decimal));
            m_orderItems.Columns.Add("TotalAmount", typeof(decimal));
            m_orderItems.Columns.Add("Remark", typeof(string));
            m_orderItems.Columns.Add("RequestFilePath", typeof(string));
            m_orderItems.Columns.Add("OutputFilePath", typeof(string));
            m_orderItems.Columns.Add("EditorStateJson", typeof(string));
            m_orderItems.Columns.Add("ProcessRules", typeof(System.Collections.Generic.List<OrderProcessRuleData>));

            FGrid1.DataSource = m_orderItems;
            InitOrderItemGrid();
            UpdateOrderItemTotals();
        }

        private void InitOrderItemGrid()
        {
            FGrid1.Cols.Fixed = 0;
            FGrid1.BackColor = Color.MintCream;
            FGrid1.AllowSorting = AllowSortingEnum.None;
            FGrid1.SelectionMode = SelectionModeEnum.Row;
            FGrid1.AllowEditing = true;

            // SetColumn 호출 순서대로 실제 그리드 컬럼을 배치한다.
            // 컬럼의 순서를 변경하려면 호출 순서를 바꾸면 됨
            int columnIndex = 0;
            SetColumn(ref columnIndex, "LineNo", "순번", 35, TextAlignEnum.CenterCenter, true);
            SetColumn(ref columnIndex, "ItemCode", "품목코드", 70, TextAlignEnum.CenterCenter, true);
            SetColumn(ref columnIndex, "ItemName", "품목명", 150, TextAlignEnum.LeftCenter, true);
            SetColumn(ref columnIndex, "OrderName", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "UnitPrice", "단가", 70, TextAlignEnum.RightCenter, true, "#,##0.##");
            SetColumn(ref columnIndex, "Qty", "수량", 80, TextAlignEnum.RightCenter, true, "#,##0");
            SetColumn(ref columnIndex, "TotalAmount", "합계금액", 90, TextAlignEnum.RightCenter, true, "#,##0.##");
            SetColumn(ref columnIndex, "PriceCategory", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "CategoryName", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "ApplyFrom", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "SpecText", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "UnitName", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "BillingBasis", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "PriceName", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "Remark", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "OrderItemId", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "PriceItemSeqNo", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "PriceItemPriceId", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "CustomName", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "WidthMm", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "HeightMm", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "AreaQty", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "SupplyAmount", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "VatAmount", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "RequestFilePath", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "OutputFilePath", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "EditorStateJson", string.Empty, 0, TextAlignEnum.LeftCenter, false);
            SetColumn(ref columnIndex, "ProcessRules", string.Empty, 0, TextAlignEnum.LeftCenter, false);

            FGrid1.Cols["Qty"].AllowEditing = true;

            if (FGrid1.Rows.Count > 0)
            {
                FGrid1.Rows[0].TextAlign = TextAlignEnum.CenterCenter;
            }
        }

        private void SetColumn(ref int columnIndex, string columnName, string caption, int width, TextAlignEnum align, bool visible, string format = null)
        {
            if (!FGrid1.Cols.Contains(columnName))
            {
                return;
            }

            FGrid1.Cols.Move(FGrid1.Cols[columnName].Index, columnIndex++);
            FGrid1.Cols[columnName].Caption = caption;
            FGrid1.Cols[columnName].TextAlign = align;
            FGrid1.Cols[columnName].AllowEditing = false;
            FGrid1.Cols[columnName].Visible = visible;
            FGrid1.Cols[columnName].Width = width;

            if (!string.IsNullOrWhiteSpace(format))
            {
                FGrid1.Cols[columnName].Format = format;
            }
        }

        private void tbCustName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            e.SuppressKeyPress = true;
            ApplyCustomerByCustNameSearch();
        }

        private void ApplyCustomerByCustNameSearch()
        {
            string custName = tbCustName.Text.Trim();
            if (string.IsNullOrWhiteSpace(custName))
            {
                ClearSelectedCustomer();
                return;
            }

            DataTable customers = CustomerRepository.GetCustomers(custName, string.Empty, null, null);
            if (customers.Rows.Count == 0)
            {
                ClearSelectedCustomer();
                return;
            }

            if (customers.Rows.Count == 1)
            {
                ApplySelectedCustomer(customers.Rows[0]);
                return;
            }

            ShowCustomerListDialog(custName);
        }

        private void btnConsignee_Click(object sender, EventArgs e)
        {
            using (var dialog = new DialogConsignee(m_shippingDetails))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    ApplyShippingDetails(dialog.ShippingDetails);
            }
        }

        private void ApplyShippingDetails(OrderShippingDetails details)
        {
            m_shippingDetails = details;
            tbConsignee.Text = details?.ConsigneeName ?? string.Empty;
            tbZipcode.Text = details?.ConsigneeZipCode ?? string.Empty;
            tbAddress.Text = details?.DeliveryAddress ?? string.Empty;
        }

        private void btnCustList_Click(object sender, EventArgs e)
        {
            ShowCustomerListDialog(tbCustName.Text);
        }

        private void ShowCustomerListDialog(string custName)
        {
            using (DialogCustList dialog = new DialogCustList(custName))
            {
                PositionCustomerDialog(dialog);

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                m_isInitializing = true;
                tbCustName.Text = dialog.SelectedCustName;
                m_sSelectedCustCode = tbCustCode.Text = dialog.SelectedCustCode;
                m_isInitializing = false;
                RefreshSelectedProductPrice();
            }
        }

        private void ApplySelectedCustomer(DataRow row)
        {
            string custCode = row["CustCode"].ToString().Trim();
            if (string.IsNullOrWhiteSpace(custCode))
            {
                ClearSelectedCustomer();
                return;
            }

            m_isInitializing = true;
            tbCustName.Text = row["CustName"].ToString();
            m_sSelectedCustCode = custCode;
            tbCustCode.Text = custCode;
            m_isInitializing = false;
            RefreshSelectedProductPrice();
        }

        private void ClearSelectedCustomer()
        {
            m_sSelectedCustCode = null;
            tbCustCode.Text = string.Empty;
            RefreshSelectedProductPrice();
        }

        private void btnAdd_Click(object sender, EventArgs e)
        {
            ShowPriceItemListDialog(string.Empty);
        }

        private void FGrid1_DoubleClick(object sender, EventArgs e)
        {
            if (FGrid1.Col == FGrid1.Cols["OrderName"].Index)
            {
                return;
            }

            if (!string.Equals(m_productionStatus == null ? string.Empty : m_productionStatus.Trim(),
                OrderProductionStatusHelper.ToDbText(OrderProductionStatus.New), StringComparison.Ordinal))
            {
                MessageBox.Show("진행상태가 '신규'인 주문만 품목주문정보를 수정할 수 있습니다.",
                    "품목주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (FGrid1.Row < FGrid1.Rows.Fixed)
            {
                return;
            }

            DataRow row = GetAccessoryRow(FGrid1.Row);
            if (row == null) return;
            long orderItemId = GetLong(row["OrderItemId"]);
            if (orderItemId <= 0 || m_orderId <= 0)
            {
                MessageBox.Show("저장된 주문품목만 수정할 수 있습니다.", "품목주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogPriceItemOrderItem item = CreateDialogOrderItem(row);
            using (DialogOrderInfoEdit dialog = new DialogOrderInfoEdit(m_orderId, orderItemId, item, m_sSelectedCustCode, tbCustName.Text))
            {
                PositionOrderInfoEditDialog(dialog);

                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.SelectedOrderItem == null)
                {
                    return;
                }

                UpdateOrderItemRow(row, dialog.SelectedOrderItem);
            }
        }

        private DialogPriceItemOrderItem CreateDialogOrderItem(DataRow row)
        {
            return new DialogPriceItemOrderItem
            {
                PriceItemSeqNo = GetLong(row["PriceItemSeqNo"]),
                PriceItemPriceId = GetNullableLong(row["PriceItemPriceId"]),
                ItemCode = row["ItemCode"].ToString(),
                PriceItemName = row["ItemName"].ToString(),
                CustomName = row["CustomName"].ToString(),
                SpecText = row["SpecText"].ToString(),
                BillingBasis = row["BillingBasis"].ToString(),
                UnitName = row["UnitName"].ToString(),
                PriceName = row["PriceName"].ToString(),
                WidthMm = GetNullableDecimal(row["WidthMm"]),
                HeightMm = GetNullableDecimal(row["HeightMm"]),
                Qty = GetDecimal(row["Qty"]),
                AreaQty = GetNullableDecimal(row["AreaQty"]),
                UnitPrice = GetDecimal(row["UnitPrice"]),
                SupplyAmount = GetDecimal(row["SupplyAmount"]),
                VatAmount = GetDecimal(row["VatAmount"]),
                TotalAmount = GetDecimal(row["TotalAmount"]),
                Remark = row["Remark"].ToString(),
                RequestFilePath = row.Table.Columns.Contains("RequestFilePath") && row["RequestFilePath"] != DBNull.Value ? row["RequestFilePath"].ToString() : null,
                OutputFilePath = row.Table.Columns.Contains("OutputFilePath") && row["OutputFilePath"] != DBNull.Value ? row["OutputFilePath"].ToString() : null,
                ProcessRules = row.Table.Columns.Contains("ProcessRules") && row["ProcessRules"] != DBNull.Value
                    ? (System.Collections.Generic.List<OrderProcessRuleData>)row["ProcessRules"] : null
            };
        }

        private void UpdateOrderItemRow(DataRow row, DialogPriceItemOrderItem item)
        {
            row["PriceItemSeqNo"] = item.PriceItemSeqNo;
            row["PriceItemPriceId"] = item.PriceItemPriceId.HasValue ? (object)item.PriceItemPriceId.Value : DBNull.Value;
            row["ItemCode"] = item.ItemCode;
            row["ItemName"] = item.PriceItemName;
            row["CustomName"] = item.CustomName;
            row["OrderName"] = item.CustomName;
            row["SpecText"] = item.SpecText;
            row["UnitName"] = item.UnitName;
            row["BillingBasis"] = item.BillingBasis;
            row["PriceName"] = item.PriceName;
            row["WidthMm"] = item.WidthMm.HasValue ? (object)item.WidthMm.Value : DBNull.Value;
            row["HeightMm"] = item.HeightMm.HasValue ? (object)item.HeightMm.Value : DBNull.Value;
            row["Qty"] = item.Qty;
            row["AreaQty"] = item.AreaQty.HasValue ? (object)item.AreaQty.Value : DBNull.Value;
            row["UnitPrice"] = item.UnitPrice;
            row["SupplyAmount"] = item.SupplyAmount;
            row["VatAmount"] = item.VatAmount;
            row["TotalAmount"] = item.TotalAmount;
            row["Remark"] = item.Remark;
            row["RequestFilePath"] = (object)item.RequestFilePath ?? DBNull.Value;
            row["OutputFilePath"] = (object)item.OutputFilePath ?? DBNull.Value;
            row["ProcessRules"] = (object)item.ProcessRules ?? DBNull.Value;
            UserControl cached;
            if (m_orderItemEditors != null && m_orderItemEditors.TryGetValue(row, out cached))
            {
                var banner = cached as IOrderItemEditor;
                if (banner != null)
                {
                    var state = banner.CaptureEditorState();
                    if (state.ZoomType != "FIXED_SIZE") state.ZoomType = null;
                    if (state.WidthMm != GetDecimal(row["WidthMm"]) || state.HeightMm != GetDecimal(row["HeightMm"]))
                        state.OutputServerFile = null;
                    state.WidthMm = GetDecimal(row["WidthMm"]); state.HeightMm = GetDecimal(row["HeightMm"]);
                    state.Quantity = GetDecimal(row["Qty"]);
                    string nextSourcePath = row["RequestFilePath"] == DBNull.Value ? null : row["RequestFilePath"].ToString();
                    if (!string.Equals(state.SourceFilePath, nextSourcePath, StringComparison.OrdinalIgnoreCase))
                        state.SourceServerFile = state.OutputServerFile = null;
                    state.SourceFilePath = nextSourcePath;
                    row["EditorStateJson"] = state.ToJson();
                }
                panelEdit.Controls.Remove(cached);
                if (m_orderEditor == cached) m_orderEditor = null;
                foreach (var key in new List<string>(m_materialEditors.Keys))
                    if (m_materialEditors[key] == cached) { m_materialEditors.Remove(key); m_materialRows.Remove(key); }
                cached.Dispose(); m_orderItemEditors.Remove(row);
            }
            UpdateOrderItemTotals();
            UpdateSelectedOrderEditor();
            FGrid1.Refresh();
        }

        private void PositionOrderInfoEditDialog(Form dialog)
        {
            Point parentTopLeft = PointToScreen(Point.Empty);
            Point parentRightTop = PointToScreen(new Point(ClientSize.Width, 0));
            Rectangle screen = Screen.FromControl(this).WorkingArea;

            int x = parentRightTop.X - dialog.Width - 50;
            int y = parentTopLeft.Y + 100;
            x = Math.Max(screen.Left, Math.Min(x, screen.Right - dialog.Width));
            y = Math.Max(screen.Top, Math.Min(y, screen.Bottom - dialog.Height));

            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(this.Location.X + x, y);
        }

        private void ShowPriceItemListDialog(string itemName)
        {
            using (DialogPriceItemList dialog = new DialogPriceItemList(itemName, m_sSelectedCustCode, tbCustName.Text, (string)null))
            {
                PositionPriceItemDialog(dialog);

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                AddOrderItem(new DialogPriceItemOrderItem
                {
                    PriceItemSeqNo = dialog.SelectedPriceItemSeqNo,
                    PriceItemPriceId = dialog.SelectedPriceItemPriceId,
                    ItemCode = dialog.SelectedItemCode,
                    PriceItemName = dialog.SelectedPriceItemName,
                    CustomName = dialog.SelectedPriceItemName,
                    SpecText = dialog.SelectedSpecText,
                    UnitName = dialog.SelectedUnitName,
                    BillingBasis = dialog.SelectedBillingBasis,
                    PriceName = dialog.SelectedPriceName,
                    Qty = 1m,
                    UnitPrice = dialog.SelectedUnitPrice,
                    Remark = dialog.SelectedRemark
                }, null);

                DataRow row = m_orderItems.Rows[m_orderItems.Rows.Count - 1];
                row["PriceCategory"] = dialog.SelectedPriceCategory;
                row["CategoryName"] = dialog.SelectedCategoryName;
                row["ApplyFrom"] = (object)GetDateValue(dialog.SelectedApplyFrom) ?? DBNull.Value;
                CalculateAccessoryAmounts(row);
                UpdateOrderItemTotals();
                FGrid1.Row = FGrid1.Rows.Fixed + m_orderItems.Rows.Count - 1;
                UpdateSelectedOrderEditor();
            }
        }

        private void AddOrderItem(DialogPriceItemOrderItem item, long? orderItemId)
        {
            DataRow row = m_orderItems.NewRow();
            row["LineNo"] = m_orderItems.Rows.Count + 1;
            row["OrderItemId"] = orderItemId.HasValue ? (object)orderItemId.Value : DBNull.Value;
            row["PriceItemSeqNo"] = item.PriceItemSeqNo;
            row["PriceItemPriceId"] = item.PriceItemPriceId.HasValue ? (object)item.PriceItemPriceId.Value : DBNull.Value;
            row["ItemCode"] = item.ItemCode;
            row["ItemName"] = item.PriceItemName;
            row["CustomName"] = item.CustomName;
            row["OrderName"] = item.CustomName;
            row["SpecText"] = item.SpecText;
            row["UnitName"] = item.UnitName;
            row["BillingBasis"] = item.BillingBasis;
            row["PriceName"] = item.PriceName;
            row["WidthMm"] = item.WidthMm.HasValue ? (object)item.WidthMm.Value : DBNull.Value;
            row["HeightMm"] = item.HeightMm.HasValue ? (object)item.HeightMm.Value : DBNull.Value;
            row["Qty"] = item.Qty;
            row["AreaQty"] = item.AreaQty.HasValue ? (object)item.AreaQty.Value : DBNull.Value;
            row["UnitPrice"] = item.UnitPrice;
            row["SupplyAmount"] = item.SupplyAmount;
            row["VatAmount"] = item.VatAmount;
            row["TotalAmount"] = item.TotalAmount;
            row["Remark"] = item.Remark;
            row["RequestFilePath"] = (object)item.RequestFilePath ?? DBNull.Value;
            row["OutputFilePath"] = (object)item.OutputFilePath ?? DBNull.Value;
            row["ProcessRules"] = (object)item.ProcessRules ?? DBNull.Value;
            m_orderItems.Rows.Add(row);
            UpdateOrderItemTotals();
        }

        private void btnRemove_Click(object sender, EventArgs e)
        {
            FGrid1.FinishEditing();
            DataRow row = GetAccessoryRow(FGrid1.Row);
            if (row == null) return;
            m_orderItems.Rows.Remove(row);
            ResetLineNumbers();
        }

        private DataRow GetAccessoryRow(int gridRow)
        {
            if (gridRow < FGrid1.Rows.Fixed || gridRow >= FGrid1.Rows.Count || FGrid1.Rows[gridRow].IsNode) return null;
            var view = FGrid1.Rows[gridRow].DataSource as DataRowView;
            return view == null ? null : view.Row;
        }

        private void CalculateAccessoryAmounts(DataRow row)
        {
            decimal supply = Math.Round(GetDecimal(row["UnitPrice"]) * GetDecimal(row["Qty"]), 0, MidpointRounding.AwayFromZero);
            decimal vat = Math.Round(supply * .1m, 0, MidpointRounding.AwayFromZero);
            row["SupplyAmount"] = supply;
            row["VatAmount"] = vat;
            row["TotalAmount"] = supply + vat;
        }

        private void ResetLineNumbers()
        {
            RemoveDeletedOrderEditors();
            for (int i = 0; i < m_orderItems.Rows.Count; i++)
            {
                m_orderItems.Rows[i]["LineNo"] = i + 1;
            }
            UpdateOrderItemTotals();
            UpdateSelectedOrderEditor();
        }

        private void UpdateOrderItemTotals()
        {
            UpdateOrderPriceSummary(false);
            FGrid1.Subtotal(AggregateEnum.Clear);
            if (!FGrid1.Cols["SupplyAmount"].Visible && !FGrid1.Cols["VatAmount"].Visible && !FGrid1.Cols["TotalAmount"].Visible)
            {
                return;
            }

            FGrid1.SubtotalPosition = SubtotalPositionEnum.BelowData;
            if (m_orderItems.Rows.Count == 0)
            {
                FGrid1.Rows.InsertNode(FGrid1.Rows.Fixed, 0);
                FGrid1[FGrid1.Rows.Fixed, "TotalAmount"] = 0m;
            }
            foreach (string columnName in new[] { "SupplyAmount", "VatAmount", "TotalAmount" })
            {
                if (FGrid1.Cols[columnName].Visible)
                {
                    FGrid1.Subtotal(AggregateEnum.Sum, -1, -1, FGrid1.Cols[columnName].Index, "합계");
                }
            }

            if (FGrid1.Rows.Count > FGrid1.Rows.Fixed)
            {
                int totalRow = FGrid1.Rows.Count - 1;
                if (FGrid1.Rows[totalRow].IsNode)
                {
                    FGrid1[totalRow, "ItemName"] = "금액 합계";
                    FGrid1.Rows[totalRow].AllowEditing = false;
                }
            }
        }

        private void PositionCustomerDialog(Form dialog)
        {
            Rectangle buttonBounds = c1InputPanel1.GetItemBounds(btnCustList);
            Point buttonRight = c1InputPanel1.PointToScreen(new Point(buttonBounds.Right, buttonBounds.Top));
            PositionDialog(dialog, buttonRight);
        }

        private void PositionPriceItemDialog(Form dialog)
        {
            Point location = PointToScreen(new Point(ClientSize.Width / 2 - 20, 20));
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int x = Math.Max(workingArea.Left, Math.Min(location.X, workingArea.Right - dialog.Width));
            int y = Math.Max(workingArea.Top, Math.Min(location.Y, workingArea.Bottom - dialog.Height));
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(x, y);
        }

        private void PositionDialog(Form dialog, Point basePoint)
        {
            Rectangle screen = Screen.FromControl(this).WorkingArea;
            int x = basePoint.X + 6;
            int y = basePoint.Y;

            if (x + dialog.Width > screen.Right)
            {
                x = Math.Max(screen.Left, PointToScreen(Point.Empty).X - dialog.Width - 6);
            }

            if (y + dialog.Height > screen.Bottom)
            {
                y = Math.Max(screen.Top, screen.Bottom - dialog.Height);
            }

            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(x, y);
        }

        private async void btnWorkOrder_Click(object sender, EventArgs e)
        {
            btnWorkOrder.Enabled = false;
            try
            {
                var source = (m_orderEditor as IOrderSourceEditor)?.SourceDocument ?? m_sourceDocument;
                if (source != null)
                {
                    await source.EnsureLoadedAsync();
                    if (IsDisposed || Disposing) return;
                    if (source.IsPreviewBusy)
                    {
                        MessageBox.Show(this, "주문 이미지 미리보기를 불러오는 중입니다.", "작업지시서",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                }

                var editor = m_orderEditor as IOrderItemEditor;
                var settings = editor?.CaptureEditorState();
                decimal quantity = GetDecimal(tbQty.Value);
                var order = new DeliveryWorkOrder
                {
                    OrderNo = m_orderId > 0 ? tbOrderNo.Text.Trim() : null,
                    WrittenAt = GetDateValue(dtmOrder.Value),
                    DueAt = (m_linkedOrderId.HasValue ? m_linkedDueAt : GetDateValue(dtmDelivery.Value)) ?? default(DateTime),
                    Customer = tbCustName.Text,
                    Delivery = cbDeliveryType.Text,
                    Equipment = GetSelectedEquipmentName(),
                    Paper = string.IsNullOrWhiteSpace(cbCategoryName.Text) || cbCategoryName.Text == "[선택]" ? cbItem.Text : cbCategoryName.Text,
                    Size = editor != null && editor.WidthMm > 0 && editor.HeightMm > 0
                        ? FormattableString.Invariant($"{editor.WidthMm:0.####}x{editor.HeightMm:0.####}") : "",
                    Quantity = quantity > 0 ? quantity.ToString("0.####", CultureInfo.InvariantCulture) + "장" : "",
                    Coating = (m_orderEditor as IOrderCoatingEditor)?.WorkOrderCoating,
                    Finishing = settings == null ? "" : string.Join(", ", settings.GetPostProcesses().Select(process =>
                        process.ProcessCode == "WOOD" && process.Parameters.TypeCode == "TOP_BOTTOM" ? "상하각목" : process.ProcessName)),
                    Materials = string.Join(", ", m_orderItems.Rows.Cast<DataRow>().Select(row =>
                        $"{row["OrderName"]} {row["Qty"]:0.####}{row["UnitName"]}".Trim())),
                    Remarks = tbRemark.Text,
                    CoverImage = pictureBox1.Image ?? source?.CurrentImage
                };

                using (var dialog = new DialogWorkOrder(order, CreateOrderNumberForWorkOrderAsync))
                    dialog.ShowDialog(this);
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(this, "작업지시서를 열 수 없습니다.\r\n" + ex.Message, "작업지시서", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!IsDisposed && !Disposing) btnWorkOrder.Enabled = true;
            }
        }

        private async void btnSave_Click(object sender, EventArgs e)
        {
            await SaveOrderAsync(this, false);
        }

        private async Task<string> CreateOrderNumberForWorkOrderAsync(IWin32Window owner)
        {
            if (m_orderId > 0) return tbOrderNo.Text.Trim();
            return await SaveOrderAsync(owner, true);
        }

        private async Task<string> SaveOrderAsync(IWin32Window owner, bool keepEditing)
        {
            if (m_isSaving) return null;
            FGrid1.FinishEditing();
            BindingContext[m_orderItems].EndCurrentEdit();
            if (!(keepEditing ? ValidateOrderForSave(owner) : CheckValidation())) return null;

            m_isSaving = true;
            Enabled = false;
            string previousSaveText = btnSave.Text;
            btnSave.Text = "미리보기 저장 중…";
            try
            {
                var sourceEditor = m_orderEditor as IOrderSourceEditor;
                var document = sourceEditor == null ? m_sourceDocument : sourceEditor.SourceDocument;
                var snapshot = await document.CapturePreviewSnapshotAsync(System.Threading.CancellationToken.None);
                if (IsDisposed || Disposing) return null;
                var order = CreateOrderSaveData();
                order.PreviewSnapshotJson = snapshot == null ? null : snapshot.ToJson();
                m_orderId = OrderRepository.SaveOrderWithIdentifiers(order, out string newOrderNo, out List<long> itemIds);
                document.KeepWorkingResize();
                m_savedSourcePreview = snapshot;
                if (keepEditing) ApplySavedOrderIdentifiers(newOrderNo, itemIds);
            }
            catch (OperationCanceledException) { return null; }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                    MessageBox.Show(owner, "저장 중 오류가 발생했습니다.\r\n" + ex.Message, "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
            finally
            {
                m_isSaving = false;
                if (!IsDisposed && !Disposing) { Enabled = true; btnSave.Text = previousSaveText; }
            }
            string orderNo = keepEditing ? tbOrderNo.Text.Trim() : null;
            OrderSaved?.Invoke(this, keepEditing ? new OrderSavedForWorkOrderEventArgs() : EventArgs.Empty);
            return orderNo;
        }

        private void ApplySavedOrderIdentifiers(string orderNo, List<long> itemIds)
        {
            m_DialogMode = DialogMode.Edit;
            inputGroupHeader1.Text = "주문 수정";
            tbOrderNo.Text = orderNo;
            tbOrderNo.ToolTipText = string.Empty;
            inputButton1.Enabled = false;
            for (int i = 0; i < itemIds.Count; i++)
                m_orderItems.Rows[i]["OrderItemId"] = itemIds[i];
        }

        private OrderSaveData CreateOrderSaveData()
        {
            return new OrderSaveData
            {
                OrderId = m_DialogMode == DialogMode.Edit && m_orderId > 0 ? (long?)m_orderId : null,
                LinkToOrderId = m_linkedOrderId,
                OrderDate = GetDateValue(dtmOrder.Value) ?? DateTime.Today,
                CustCode = m_sSelectedCustCode,
                OrderChannel = cbChannel.Text.Trim(),
                DeliveryType = cbDeliveryType.Text.Trim(),
                DeliveryFee = GetDecimal(tbDeliveryFee.Value),
                RequestedDueAt = m_linkedOrderId.HasValue ? m_linkedDueAt : GetDateValue(dtmDelivery.Value),
                OrderTitle = tbOrderName.Text.Trim(),
                SpecText = tbSpec.Text,
                OrderDescription = tbRemark.Text,
                DeliveryAddress = tbAddress.Text.Trim(),
                ShippingDetails = m_shippingDetails,
                ProductionStatus = m_productionStatus,
                SourceChannel = "직접입력",
                CreatedBy = Environment.UserName,
                DesignPadStateJson = CaptureDesignPadState(),
                Items = CreateOrderItemSaveDataList()
            };
        }

        private System.Collections.Generic.List<OrderItemSaveData> CreateOrderItemSaveDataList()
        {
            System.Collections.Generic.List<OrderItemSaveData> items = new System.Collections.Generic.List<OrderItemSaveData>();
            foreach (DataRow row in m_orderItems.Rows)
            {
                UserControl cached;
                if (m_orderItemEditors != null && m_orderItemEditors.TryGetValue(row, out cached))
                {
                    var banner = cached as IOrderItemEditor;
                    if (banner != null)
                    {
                        var state = banner.CaptureEditorState();
                        if (state.WidthMm != GetDecimal(row["WidthMm"]) || state.HeightMm != GetDecimal(row["HeightMm"]) || state.Quantity != GetDecimal(row["Qty"]))
                            UpdateBannerOrderValues(row, banner);
                        row["EditorStateJson"] = state.ToJson();
                        row["RequestFilePath"] = (object)state.SourceFilePath ?? DBNull.Value;
                    }
                }
                decimal? width = GetStoredDecimal(row["WidthMm"]);
                decimal? height = GetStoredDecimal(row["HeightMm"]);
                decimal? areaPerQty = width.HasValue && height.HasValue
                    ? (decimal?)(width.Value * height.Value / 1000000M)
                    : null;

                items.Add(new OrderItemSaveData
                {
                    OrderItemId = GetNullableLong(row["OrderItemId"]),
                    LineNo = GetInt(row["LineNo"]),
                    PriceItemSeqNo = GetLong(row["PriceItemSeqNo"]),
                    PriceItemPriceId = GetNullableLong(row["PriceItemPriceId"]),
                    ItemCode = row["ItemCode"].ToString(),
                    ItemName = row["ItemName"].ToString(),
                    CustomName = row["OrderName"].ToString(),
                    SpecText = row["SpecText"].ToString(),
                    BillingBasis = row["BillingBasis"].ToString(),
                    WidthMm = width,
                    HeightMm = height,
                    AreaPerQty = areaPerQty,
                    Qty = GetStoredDecimal(row["Qty"]),
                    AreaQty = GetStoredDecimal(row["AreaQty"]),
                    UnitPrice = GetStoredDecimal(row["UnitPrice"]),
                    SupplyAmount = GetDecimal(row["SupplyAmount"]),
                    VatAmount = GetDecimal(row["VatAmount"]),
                    TotalAmount = GetDecimal(row["TotalAmount"]),
                    ItemDescription = row["Remark"].ToString(),
                    ProductionStatus = m_productionStatus,
                    EditorStateJson = row["EditorStateJson"] == DBNull.Value ? null : row["EditorStateJson"].ToString(),
                    RequestFilePath = row["RequestFilePath"] == DBNull.Value ? null : row["RequestFilePath"].ToString(),
                    OutputFilePath = row["OutputFilePath"] == DBNull.Value ? null : row["OutputFilePath"].ToString(),
                    ProcessRules = row["ProcessRules"] == DBNull.Value ? null : (System.Collections.Generic.List<OrderProcessRuleData>)row["ProcessRules"]
                });
            }

            return items;
        }

        private void LoadOrder()
        {
            DataRow row = OrderRepository.GetOrderForEdit(m_orderId);
            if (row == null)
            {
                MessageBox.Show("주문정보를 찾을 수 없습니다.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                OrderFound = false;
                return;
            }

            ApplyLoadedOrder(row);
            LoadOrderItems();
            m_savedSourcePreview = OrderPreviewSnapshotRepository.Get(m_orderId);
            ApplyDesignPadState(OrderDesignPadStateRepository.Get(m_orderId));
            m_isInitializing = false;
        }

        private void ApplyLoadedOrder(DataRow row)
        {
            m_isInitializing = true;
            tbOrderNo.Text = Convert.ToString(row["OrderNo"]);
            tbOrderName.Text = row.Table.Columns.Contains("OrderTitle") ? Convert.ToString(row["OrderTitle"]) : string.Empty;
            SetLinkedHeaderLocked(row.Table.Columns.Contains("OrderGroupSequence") && row["OrderGroupSequence"] != DBNull.Value);
            tbSpec.Text = row.Table.Columns.Contains("SpecText") ? Convert.ToString(row["SpecText"]) : string.Empty;
            dtmOrder.Value = GetDateValue(row["OrderDate"]) ?? DateTime.Today;
            tbCustName.Text = row["CustName"].ToString();
            tbCustCode.Text = row["CustCode"].ToString();
            m_sSelectedCustCode = tbCustCode.Text;
            SelectComboText(cbChannel, row["OrderChannel"].ToString());
            SelectComboText(cbDeliveryType, row["DeliveryType"].ToString());
            tbDeliveryFee.Value = GetDecimal(row["DeliveryFee"]);
            m_productionStatus = row["ProductionStatus"].ToString();
            tbRemark.Text = row["OrderDescription"].ToString();
            ApplyShippingDetails(OrderShippingDetails.FromOrder(row));

            DateTime? dueAt = GetDateValue(row["RequestedDueAt"]);
            if (dueAt.HasValue)
            {
                dtmDelivery.Value = dueAt.Value;
            }

        }

        private void LoadOrderItems()
        {
            DataTable items = OrderRepository.GetOrderItemsForEdit(m_orderId);
            items.Columns.Add("ProcessRules", typeof(System.Collections.Generic.List<OrderProcessRuleData>));
            foreach (DataRow item in items.Rows)
                item["ProcessRules"] = OrderProcessRuleRepository.GetRules(m_orderId, GetLong(item["OrderItemId"]));
            ApplyLoadedOrderItems(items);
        }

        private void ApplyLoadedOrderItems(DataTable items)
        {
            m_isLoadingOrderItems = true;
            try
            {
                m_orderItems.Rows.Clear();

                foreach (DataRow row in items.Rows)
                {
                    DialogPriceItemOrderItem item = CreateDialogOrderItem(row);
                    item.Remark = row["ItemDescription"].ToString();
                    if (row.Table.Columns.Contains("ProcessRules") && row["ProcessRules"] != DBNull.Value)
                        item.ProcessRules = (System.Collections.Generic.List<OrderProcessRuleData>)row["ProcessRules"];

                    AddOrderItem(item, GetNullableLong(row["OrderItemId"]));
                    DataRow addedRow = m_orderItems.Rows[m_orderItems.Rows.Count - 1];
                    addedRow["PriceCategory"] = row["PriceCategory"];
                    addedRow["CategoryName"] = row["CategoryName"];
                    addedRow["ApplyFrom"] = row["ApplyFrom"];
                    addedRow["OrderName"] = row["CustomName"];
                    if (row.Table.Columns.Contains("EditorStateJson")) addedRow["EditorStateJson"] = row["EditorStateJson"];
                }
            }
            finally { m_isLoadingOrderItems = false; }

            if (m_orderItems.Rows.Count > 0) FGrid1.Row = FGrid1.Rows.Fixed;
            ResetLineNumbers();
        }

        private bool CheckValidation()
        {
            return ValidateOrderForSave(this);
        }

        private bool ValidateOrderForSave(IWin32Window owner)
        {
            if (string.IsNullOrWhiteSpace(m_sSelectedCustCode))
            {
                MessageBox.Show(owner, "거래처를 선택해주세요.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }

            if (cbItem.SelectedIndex < 0 || string.IsNullOrWhiteSpace(cbItem.Text) || cbItem.Text == "[선택]")
            {
                MessageBox.Show(owner, "제품을 선택해주세요", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            UpdateAutomaticSpecification();
            if (string.IsNullOrWhiteSpace(tbSpec.Text))
            {
                MessageBox.Show(owner, "원본파일을 불러와 규격을 확인해주세요.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            foreach (DataRow row in m_orderItems.Rows)
            {
                if (row["OrderName"].ToString().Length > 50)
                {
                    MessageBox.Show(owner, "주문명은 50자 이내로 입력해주세요.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return false;
                }
            }
            var activeEditor = m_orderEditor as IOrderItemEditor;
            if (activeEditor != null && activeEditor.IsProcessing)
            {
                MessageBox.Show(owner, "파일 처리가 완료된 후 저장해주세요.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            if (m_orderItemEditors != null)
                foreach (UserControl editor in m_orderItemEditors.Values)
                {
                    var banner = editor as IOrderItemEditor;
                    if (banner != null && banner.IsProcessing)
                    {
                        MessageBox.Show(owner, "파일 처리가 완료된 후 저장해주세요.", "주문정보", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return false;
                    }
                }
            return true;
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            EventHandler handler = CancelRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private DateTime? GetDateValue(object value)
        {
            if (value == null || value == DBNull.Value)
            {
                return null;
            }

            DateTime result;
            return DateTime.TryParse(value.ToString(), out result) ? (DateTime?)result : null;
        }

        private long GetLong(object value)
        {
            long result;
            return value != null && value != DBNull.Value && long.TryParse(value.ToString(), out result) ? result : 0L;
        }

        private long? GetNullableLong(object value)
        {
            long result = GetLong(value);
            return result > 0L ? (long?)result : null;
        }

        private int GetInt(object value)
        {
            int result;
            return value != null && value != DBNull.Value && int.TryParse(value.ToString(), out result) ? result : 0;
        }

        private decimal GetDecimal(object value)
        {
            if (value == null || value == DBNull.Value)
            {
                return 0M;
            }

            decimal result;
            return decimal.TryParse(value.ToString(), out result) ? result : 0M;
        }

        private decimal? GetStoredDecimal(object value)
        {
            decimal number;
            return value != null && value != DBNull.Value && decimal.TryParse(value.ToString(), out number) ? (decimal?)number : null;
        }

        private decimal? GetNullableDecimal(object value)
        {
            decimal result = GetDecimal(value);
            return result > 0M ? (decimal?)result : null;
        }
    }

    internal sealed class OrderSavedForWorkOrderEventArgs : EventArgs { }
}
