using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using PineTree.Classes;

namespace PineTree.UserControls
{
    public partial class UcPriceCustomer : UserControl
    {
        private DataTable _grades;

        public UcPriceCustomer()
        {
            InitializeComponent();
            Load += async delegate { await LoadGradesAsync(); };
            btnSelect.Click += async delegate { await LoadGradesAsync(); };
            Disposed += delegate { if (_grades != null) _grades.Dispose(); };

            priceItemGrid.Columns.Add(new PagedGridColumn("CustName", "거래처", 0, ContentAlignment.MiddleLeft));
            priceItemGrid.Columns.Add(new PagedGridColumn("PriceItemName", "상품", 0, ContentAlignment.MiddleLeft));
            priceItemGrid.Columns.Add(new PagedGridColumn("PricesGrade", "적용 등급", 170, ContentAlignment.MiddleCenter));
            priceItemGrid.PageChanged += delegate { BindPage(); };
            priceItemGrid.Resize += delegate { ResizePage(); };
            ResizePage();
        }

        private async Task LoadGradesAsync()
        {
            if (!btnSelect.Enabled) return;
            btnSelect.Enabled = false;
            try
            {
                DataTable grades = await Task.Run(PriceItemRepository.GetCustomerPriceItemGrades);
                if (Disposing || IsDisposed)
                {
                    grades.Dispose();
                    return;
                }

                if (_grades != null) _grades.Dispose();
                _grades = grades;
                priceItemGrid.TotalCount = grades.Rows.Count;
                priceItemGrid.PageIndex = 1;
                BindPage();
            }
            catch (Exception ex)
            {
                if (!Disposing && !IsDisposed)
                    MessageBox.Show(this, "거래처별 적용 등급을 조회하지 못했습니다.\r\n" + ex.Message,
                        "거래처별 적용 등급", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                if (!Disposing && !IsDisposed) btnSelect.Enabled = true;
            }
        }

        private void ResizePage()
        {
            priceItemGrid.PageSize = Math.Max(1, (priceItemGrid.Height - 36 - 52) / 41);
            BindPage();
        }

        private void BindPage()
        {
            if (_grades == null) return;
            int start = (priceItemGrid.PageIndex - 1) * priceItemGrid.PageSize;
            int end = Math.Min(start + priceItemGrid.PageSize, _grades.Rows.Count);
            var rows = new List<Dictionary<string, PagedGridCell>>();
            for (int index = start; index < end; index++)
            {
                DataRow item = _grades.Rows[index];
                rows.Add(new Dictionary<string, PagedGridCell>
                {
                    { "CustName", new PagedGridCell(Convert.ToString(item["CustName"])) },
                    { "PriceItemName", new PagedGridCell(Convert.ToString(item["PriceItemName"])) },
                    { "PricesGrade", new PagedGridCell(Convert.ToString(item["PricesGrade"])) }
                });
            }
            priceItemGrid.SetRows(rows);
        }
    }
}

