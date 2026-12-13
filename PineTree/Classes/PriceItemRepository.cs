using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace PineTree.Classes
{
    public static class PriceItemRepository
    {
        public static event EventHandler DedicatedPriceItemSaved;

        public class DedicatedPriceItemSaveResult
        {
            public long PriceItemSeqNo { get; set; }
            public long PriceItemPriceId { get; set; }
            public string ItemCode { get; set; }
        }

        public static DataTable GetPriceCategories()
        {
            return GetPriceCategories(null);
        }

        public static DataTable GetEquipment()
        {
            return DB.MySqlQueryRead(@"
SELECT EquipmentId, EquipmentName FROM Equipment
WHERE IsActive = 1 ORDER BY EquipmentId", null);
        }

        private static void AppendEquipmentFilter(StringBuilder sql, List<ParamValuePair> parameters, int? equipmentId, bool includeUnassigned = false)
        {
            if (!equipmentId.HasValue) return;
            // EXISTS keeps common items on a single row.
            sql.AppendLine(@"AND (EXISTS (
    SELECT 1 FROM PriceItemEquipment pie
    INNER JOIN Equipment e ON e.EquipmentId = pie.EquipmentId
    WHERE pie.PriceItemSeqNo = pi.SeqNo
      AND e.EquipmentId = @EquipmentId AND e.IsActive = 1)");
            if (includeUnassigned)
                sql.AppendLine(@"OR NOT EXISTS (SELECT 1 FROM PriceItemEquipment pie WHERE pie.PriceItemSeqNo = pi.SeqNo)");
            sql.AppendLine(")");
            parameters.Add(new ParamValuePair("@EquipmentId", equipmentId.Value));
        }

        public static DataTable GetPriceCategories(int? equipmentId)
        {
            return GetPriceCategories(equipmentId, "PriceItems");
        }

        public static DataTable GetPineTreePriceCategories()
        {
            return GetPriceCategories(null, GetPineTreeCatalogTable(false));
        }

        public static DataTable GetPineTreeAccessoryPriceCategories()
        {
            return GetPriceCategories(null, GetPineTreeCatalogTable(true));
        }

        public static DataTable GetDesignPadPriceCategories(int equipmentId)
        {
            return GetPriceCategories(equipmentId, GetPineTreeCatalogTable(false), designPadProducts: true);
        }

        private static DataTable GetPriceCategories(int? equipmentId, string table, bool designPadProducts = false)
        {
            StringBuilder sql = new StringBuilder($@"
SELECT pi.PriceCategory
FROM {table} pi
LEFT JOIN ProductCategory pc
    ON pc.Category = pi.PriceCategory
    AND pc.ParentName IS NULL
WHERE pi.PriceCategory IS NOT NULL
AND pi.PriceCategory <> ''
");
            var parameters = new List<ParamValuePair>();
            if (table == "PriceItems") sql.AppendLine("AND pi.IsActive = 1");
            if (designPadProducts) sql.AppendLine("AND pi.ItemType = 'PRODUCT'");
            AppendEquipmentFilter(sql, parameters, equipmentId, includeUnassigned: designPadProducts);
            sql.AppendLine(@"GROUP BY pi.PriceCategory, pc.SortOrder
ORDER BY pc.SortOrder IS NULL, CAST(NULLIF(pc.SortOrder, '') AS UNSIGNED), pi.PriceCategory");
            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        public static DataTable GetCategoryNames(string priceCategory)
        {
            return GetCategoryNames(priceCategory, null);
        }

        public static DataTable GetCategoryNames(string priceCategory, int? equipmentId)
        {
            return GetCategoryNames(priceCategory, equipmentId, "PriceItems");
        }

        public static DataTable GetPineTreeCategoryNames(string priceCategory, bool accessory = false)
        {
            return GetCategoryNames(priceCategory, null, GetPineTreeCatalogTable(accessory));
        }

        public static DataTable GetDesignPadCategoryNames(string priceCategory, int equipmentId)
        {
            return GetCategoryNames(priceCategory, equipmentId, GetPineTreeCatalogTable(false), designPadProducts: true);
        }

        private static DataTable GetCategoryNames(string priceCategory, int? equipmentId, string table, bool designPadProducts = false)
        {
            StringBuilder sql = new StringBuilder();
            List<ParamValuePair> parameters = new List<ParamValuePair>();

            sql.AppendLine("SELECT pi.CategoryName");
            sql.AppendLine($"FROM {table} pi");
            sql.AppendLine("LEFT JOIN ProductCategory pc");
            sql.AppendLine("    ON pc.Category = pi.CategoryName");
            sql.AppendLine("    AND pc.ParentName = pi.PriceCategory");
            sql.AppendLine("WHERE pi.CategoryName IS NOT NULL");
            sql.AppendLine("AND pi.CategoryName <> ''");
            if (table == "PriceItems") sql.AppendLine("AND pi.IsActive = 1");
            if (designPadProducts) sql.AppendLine("AND pi.ItemType = 'PRODUCT'");

            if (!string.IsNullOrWhiteSpace(priceCategory))
            {
                sql.AppendLine("AND pi.PriceCategory = @PriceCategory");
                parameters.Add(new ParamValuePair("@PriceCategory", priceCategory.Trim()));
            }

            AppendEquipmentFilter(sql, parameters, equipmentId, includeUnassigned: designPadProducts);
            sql.AppendLine("GROUP BY pi.CategoryName, pc.SortOrder");
            sql.AppendLine("ORDER BY pc.SortOrder IS NULL, CAST(NULLIF(pc.SortOrder, '') AS UNSIGNED), pi.CategoryName");

            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        public static DataTable GetPriceItemNames(string priceCategory, string categoryName)
        {
            return GetPriceItemNames(priceCategory, categoryName, null);
        }

        public static DataTable GetPriceItemNames(string priceCategory, string categoryName, int? equipmentId)
        {
            return GetPriceItemNames(priceCategory, categoryName, equipmentId, "PriceItems");
        }

        public static DataTable GetDesignPadPriceItemNames(string priceCategory, string categoryName, int equipmentId)
        {
            return GetPriceItemNames(priceCategory, categoryName, equipmentId, GetPineTreeCatalogTable(false));
        }

        private static DataTable GetPriceItemNames(string priceCategory, string categoryName, int? equipmentId, string table)
        {
            var sql = new StringBuilder($@"
SELECT pi.PriceItemName
FROM {table} pi
WHERE pi.ItemType = 'PRODUCT'
AND pi.PriceCategory = @PriceCategory
AND pi.CategoryName = @CategoryName
AND pi.PriceItemName IS NOT NULL
AND TRIM(pi.PriceItemName) <> ''
");

            var parameters = new List<ParamValuePair>
            {
                new ParamValuePair("@PriceCategory", (priceCategory ?? string.Empty).Trim()),
                new ParamValuePair("@CategoryName", (categoryName ?? string.Empty).Trim())
            };
            if (table == "PriceItems") sql.AppendLine("AND pi.IsActive = 1");
            AppendEquipmentFilter(sql, parameters, equipmentId, includeUnassigned: table != "PriceItems");
            // A name may have several specifications/customer prices. Show it once
            // at its earliest configured position; new, unnumbered items go last.
            sql.AppendLine(@"GROUP BY pi.PriceItemName
ORDER BY MIN(pi.SortOrder) IS NULL, MIN(pi.SortOrder), MIN(pi.SeqNo)");
            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        public static DataTable GetPriceItemCustomers()
        {
            string sql = @"
SELECT DISTINCT c.CustCode, c.CustName
FROM PriceItems pi
INNER JOIN Customers c ON c.CustCode = pi.CustCode
WHERE pi.CustCode IS NOT NULL
AND pi.CustCode <> ''
ORDER BY c.CustName, c.CustCode";

            return DB.MySqlQueryRead(sql, null);
        }

        public static DataTable GetDesignPadProductPrices(string priceCategory, string categoryName, string priceItemName, string custCode, int? equipmentId)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, custCode, false, false, false, equipmentId, true);
        }

        public static DataTable GetPriceItemsForCustomer(string priceCategory, string categoryName, string priceItemName, string custCode)
        {
            return GetPriceItemsForCustomer(priceCategory, categoryName, priceItemName, custCode, null);
        }

        public static DataTable GetPriceItemsForCustomer(string priceCategory, string categoryName, string priceItemName, string custCode, int? equipmentId)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, custCode, true, string.IsNullOrWhiteSpace(custCode), false, equipmentId);
        }

        public static DataTable GetPriceItems(string priceCategory, string categoryName, string priceItemName)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, null, false);
        }

        public static DataTable GetPriceItemsForManagement(string priceCategory, string categoryName, string priceItemName, int? equipmentId)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, null, false, false,
                equipmentId: equipmentId, managementList: true);
        }

        private static string GetPineTreeCatalogTable(bool accessory)
        {
            return accessory ? "PineTreeAccessory" : "PineTreeItems";
        }

        public static DataTable GetPineTreeItems(string priceCategory, string categoryName, string priceItemName, bool accessory = false)
        {
            var sql = new StringBuilder($@"
SELECT pi.SeqNo, pi.PriceCategory, pi.CategoryName, pi.PriceItemName, pi.ItemCode,
       pi.SpecText, pi.UnitName, pi.BillingBasis, NULL AS Remark
FROM {GetPineTreeCatalogTable(accessory)} pi
LEFT JOIN ProductCategory pcParent ON pcParent.Category = pi.PriceCategory AND pcParent.ParentName IS NULL
LEFT JOIN ProductCategory pcChild ON pcChild.Category = pi.CategoryName AND pcChild.ParentName = pi.PriceCategory
WHERE 1 = 1
");
            var parameters = new List<ParamValuePair>();
            AppendPriceItemSearch(sql, parameters, priceCategory, categoryName, priceItemName, null, false);
            sql.AppendLine(@"ORDER BY pcParent.SortOrder IS NULL, CAST(NULLIF(pcParent.SortOrder, '') AS UNSIGNED),
    pi.PriceCategory, pcChild.SortOrder IS NULL, CAST(NULLIF(pcChild.SortOrder, '') AS UNSIGNED),
    pi.CategoryName, pi.ItemCode, pi.PriceItemName, pi.SeqNo");
            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        public static DataTable GetPineTreeItemCategoryOptions(string parentCategory, bool accessory = false)
        {
            if (parentCategory == null)
            {
                if (accessory)
                {
                    const string accessoryRootSql = @"
SELECT Category AS Name
FROM ProductCategory
WHERE ParentName IS NULL
ORDER BY SeqNo";
                    return DB.MySqlQueryRead(accessoryRootSql, null);
                }

                const string rootSql = @"
SELECT DISTINCT Category AS Name
FROM ProductCategory
WHERE ParentName IS NULL AND CategoryType = @CategoryType AND Category <> ''
ORDER BY Name";
                return DB.MySqlQueryRead(rootSql, new[] { new ParamValuePair("@CategoryType", "출력상품") });
            }

            if (accessory)
            {
                const string accessoryChildSql = @"
SELECT Category AS Name
FROM ProductCategory
WHERE ParentName = @ParentCategory AND TRIM(Category) <> ''
ORDER BY NULLIF(TRIM(SortOrder), '') IS NULL,
         CAST(NULLIF(TRIM(SortOrder), '') AS SIGNED), SeqNo";
                return DB.MySqlQueryRead(accessoryChildSql, new[] { new ParamValuePair("@ParentCategory", parentCategory) });
            }

            const string sql = @"
SELECT CONVERT(Category USING utf8mb4) COLLATE utf8mb4_unicode_ci AS Name
FROM ProductCategory WHERE ParentName = @ParentCategory AND Category <> ''
UNION
SELECT CategoryName FROM PineTreeItems WHERE PriceCategory = @ParentCategory AND CategoryName <> ''
ORDER BY Name";
            return DB.MySqlQueryRead(sql, new[] { new ParamValuePair("@ParentCategory", parentCategory) });
        }

        public static DataRow GetPineTreeItem(long seqNo, bool accessory = false)
        {
            DataTable items = DB.MySqlQueryRead($@"
SELECT PriceCategory, CategoryName, PriceItemName, ItemCode, SpecText, UnitName, BillingBasis
FROM {GetPineTreeCatalogTable(accessory)} WHERE SeqNo = @SeqNo", new[] { new ParamValuePair("@SeqNo", seqNo) });
            return items.Rows.Count == 0 ? null : items.Rows[0];
        }

        public static void SavePineTreeItem(long? seqNo, string priceCategory, string categoryName, string itemName,
            string itemCode, string specText, string unitName, string billingBasis, bool accessory = false)
        {
            const string categoryId = @"(SELECT SeqNo FROM ProductCategory
WHERE Category = COALESCE(@CategoryName, @PriceCategory)
AND ParentName <=> CASE WHEN @CategoryName IS NULL THEN NULL ELSE @PriceCategory END
ORDER BY SeqNo LIMIT 1)";

            string table = GetPineTreeCatalogTable(accessory);
            string sql = seqNo.HasValue ? $@"
UPDATE {table}
SET ProductCategoryId = CASE WHEN PriceCategory <=> @PriceCategory AND CategoryName <=> @CategoryName
                            THEN ProductCategoryId ELSE {categoryId} END,
    PriceCategory = @PriceCategory, CategoryName = @CategoryName, PriceItemName = @ItemName,
    ItemCode = @ItemCode, SpecText = @SpecText, UnitName = @UnitName, BillingBasis = @BillingBasis
WHERE SeqNo = @SeqNo" : $@"
INSERT INTO {table}
    (PriceCategory, CategoryName, PriceItemName, ItemCode, SpecText, UnitName, BillingBasis, ItemType, ProductCategoryId)
VALUES (@PriceCategory, @CategoryName, @ItemName, @ItemCode, @SpecText, @UnitName, @BillingBasis, @ItemType, {categoryId})";

            int affected = DB.Execute(sql, new[]
            {
                new ParamValuePair("@SeqNo", seqNo),
                new ParamValuePair("@PriceCategory", priceCategory.Trim()),
                new ParamValuePair("@CategoryName", EmptyToNull(categoryName)),
                new ParamValuePair("@ItemName", itemName.Trim()),
                new ParamValuePair("@ItemCode", itemCode.Trim()),
                new ParamValuePair("@SpecText", EmptyToNull(specText)),
                new ParamValuePair("@UnitName", EmptyToNull(unitName)),
                new ParamValuePair("@BillingBasis", EmptyToNull(billingBasis) ?? "AREA"),
                new ParamValuePair("@ItemType", accessory ? "ACCESSORY" : "PRODUCT")
            });
            if (seqNo.HasValue && affected == 0 && GetPineTreeItem(seqNo.Value, accessory) == null)
                throw new InvalidOperationException("수정할 품목을 찾을 수 없습니다.");
        }

        public static DataTable GetProductGradePrices(string priceCategory, string categoryName, string priceItemName, int? equipmentId)
        {
            var sql = new StringBuilder(@"
SELECT pi.PriceItemName,
    MAX(CASE WHEN price.PricesGrade = 'BASE' THEN price.UnitPrice END) AS BasePrice,
    MAX(CASE WHEN price.PricesGrade = 'A' THEN price.UnitPrice END) AS PriceA,
    MAX(CASE WHEN price.PricesGrade = 'B' THEN price.UnitPrice END) AS PriceB,
    MAX(CASE WHEN price.PricesGrade = 'C' THEN price.UnitPrice END) AS PriceC
FROM PriceItems pi
LEFT JOIN (
    SELECT PriceItemSeqNo, PricesGrade, UnitPrice,
        ROW_NUMBER() OVER (PARTITION BY PriceItemSeqNo, PricesGrade
            ORDER BY ApplyFrom DESC, PriceItemPriceId DESC) AS GradeRank
    FROM PriceItemPrices
    WHERE ApplyFrom <= CURDATE() AND (EffectiveTo IS NULL OR EffectiveTo >= CURDATE())
) price ON price.PriceItemSeqNo = pi.SeqNo AND price.GradeRank = 1
WHERE pi.IsActive = 1
");
            var parameters = new List<ParamValuePair>();
            AppendPriceItemSearch(sql, parameters, priceCategory, categoryName, priceItemName, equipmentId, false);
            sql.AppendLine("GROUP BY pi.SeqNo, pi.PriceCategory, pi.CategoryName, pi.PriceItemName");
            sql.AppendLine("ORDER BY pi.PriceCategory, pi.CategoryName, pi.PriceItemName, pi.SeqNo");
            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        public static DataTable GetCustomerPriceItemGrades()
        {
            const string sql = @"
SELECT c.CustName, pi.PriceItemName, grades.PricesGrade
FROM CustomerPriceItemGrades grades
INNER JOIN Customers c ON c.CustCode = grades.CustCode
INNER JOIN PriceItems pi ON pi.SeqNo = grades.PriceItemSeqNo
WHERE pi.IsActive = 1
ORDER BY c.CustName, pi.PriceItemName, c.CustCode, pi.SeqNo";
            return DB.MySqlQueryRead(sql, null);
        }

        public static DataTable GetPriceItems(string priceCategory, string categoryName, string priceItemName, string custCode)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, custCode, false);
        }

        public static DataTable GetPriceItems(string priceCategory, string categoryName, string priceItemName, string custCode, bool dedicatedOnly)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, custCode, dedicatedOnly, false);
        }

        public static DataTable GetBasicPriceItems(string priceCategory, string categoryName, string priceItemName)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, null, false, true);
        }

        public static DataTable GetBasicPriceItems()
        {
            return GetPriceItems(null, null, null, null, false, false, true);
        }

        public static DataTable GetBasicAccessoryPriceItems(string priceCategory, string categoryName, string priceItemName)
        {
            return GetPriceItems(priceCategory, categoryName, priceItemName, null, false, true, accessoriesOnly: true);
        }

        public static DataTable GetAccessoryPriceItems(string priceCategory, string categoryName, string priceItemName, string custCode)
        {
            using (var candidates = GetPriceItems(priceCategory, categoryName, priceItemName, custCode, false, false, accessoriesOnly: true))
                return SelectAccessoryPrices(candidates, custCode);
        }

        public static DataTable GetPineTreeAccessoryPickerItems(string priceCategory, string categoryName, string priceItemName, string custCode)
        {
            var sql = new StringBuilder(@"
SELECT pi.SeqNo, pi.ItemType, pi.Material, pi.PriceCategory, pi.CategoryName, pi.PriceItemName,
       pi.ItemCode, pi.SpecText, pi.UnitName, pi.BillingBasis,
       COALESCE(price.PriceItemSeqNo, legacy.SeqNo) AS OrderPriceItemSeqNo,
       CASE WHEN price.PriceItemSeqNo <> legacy.SeqNo THEN @CustCode ELSE legacy.CustCode END AS CustCode,
       price.PriceItemPriceId, price.PriceName, price.UnitPrice AS CurrentUnitPrice, price.ApplyFrom, price.Remark
FROM PineTreeAccessory pi
LEFT JOIN PriceItems legacy ON legacy.ItemCode = pi.ItemCode AND legacy.IsActive = 1
LEFT JOIN ProductCategory pcParent ON pcParent.Category = pi.PriceCategory AND pcParent.ParentName IS NULL
LEFT JOIN ProductCategory pcChild ON pcChild.Category = pi.CategoryName AND pcChild.ParentName = pi.PriceCategory
LEFT JOIN PriceItemPrices price ON price.PriceItemPriceId = (
    SELECT rate.PriceItemPriceId
    FROM PriceItemPrices rate
    INNER JOIN PriceItems ratedItem ON ratedItem.SeqNo = rate.PriceItemSeqNo
    WHERE ratedItem.IsActive = 1 AND rate.PricesGrade = 'BASE'
      AND rate.ApplyFrom <= CURDATE() AND (rate.EffectiveTo IS NULL OR rate.EffectiveTo >= CURDATE())
      AND (ratedItem.SeqNo = legacy.SeqNo OR (
          @CustCode <> '' AND ratedItem.CustCode = @CustCode
          AND TRIM(COALESCE(legacy.CustCode, '')) = ''
          AND TRIM(ratedItem.Material) IN ('부품', '구성품')
          AND TRIM(COALESCE(ratedItem.Material, '')) = TRIM(COALESCE(legacy.Material, ''))
          AND ratedItem.PriceCategory = legacy.PriceCategory
          AND TRIM(COALESCE(ratedItem.CategoryName, '')) = TRIM(COALESCE(legacy.CategoryName, ''))
          AND ratedItem.NormalizedPriceItemName = legacy.NormalizedPriceItemName
          AND TRIM(COALESCE(ratedItem.SpecText, '')) = TRIM(COALESCE(legacy.SpecText, ''))
          AND TRIM(COALESCE(ratedItem.UnitName, '')) = TRIM(COALESCE(legacy.UnitName, ''))
          AND TRIM(ratedItem.BillingBasis) = TRIM(legacy.BillingBasis)))
    ORDER BY (TRIM(COALESCE(ratedItem.CustCode, '')) <> '') DESC, rate.ApplyFrom DESC, rate.PriceItemPriceId DESC
    LIMIT 1)
WHERE (TRIM(COALESCE(legacy.CustCode, '')) = '' OR legacy.CustCode = @CustCode)
");
            var parameters = new List<ParamValuePair> { new ParamValuePair("@CustCode", (custCode ?? string.Empty).Trim()) };
            AppendPriceItemSearch(sql, parameters, priceCategory, categoryName, priceItemName, null, false);
            sql.AppendLine(@"ORDER BY pcParent.SortOrder IS NULL, CAST(NULLIF(pcParent.SortOrder, '') AS UNSIGNED),
    pi.PriceCategory, pcChild.SortOrder IS NULL, CAST(NULLIF(pcChild.SortOrder, '') AS UNSIGNED),
    pi.CategoryName, pi.ItemCode, pi.PriceItemName, pi.SeqNo");
            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        private static string AccessoryPriceKey(DataRow row)
        {
            var key = new StringBuilder();
            foreach (string column in new[] { "PriceCategory", "CategoryName", "PriceItemName", "SpecText", "UnitName", "BillingBasis", "Material" })
            {
                string value = Convert.ToString(row[column]).Trim();
                if (column == "PriceItemName") value = NormalizePriceItemName(value);
                key.Append(value.Length).Append(':').Append(value);
            }
            return key.ToString();
        }

        private static DataTable SelectAccessoryPrices(DataTable candidates, string custCode)
        {
            string customer = (custCode ?? string.Empty).Trim();
            var dedicatedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow row in candidates.Rows)
                if (customer.Length > 0 && string.Equals(Convert.ToString(row["CustCode"]).Trim(), customer, StringComparison.OrdinalIgnoreCase)
                    && row["CurrentUnitPrice"] != DBNull.Value)
                    dedicatedKeys.Add(AccessoryPriceKey(row));

            var result = candidates.Clone();
            foreach (DataRow row in candidates.Rows)
            {
                string owner = Convert.ToString(row["CustCode"]).Trim();
                if (owner.Length == 0 ? !dedicatedKeys.Contains(AccessoryPriceKey(row))
                    : customer.Length > 0 && string.Equals(owner, customer, StringComparison.OrdinalIgnoreCase) && row["CurrentUnitPrice"] != DBNull.Value)
                    result.ImportRow(row);
            }
            return result;
        }

        private static DataTable GetPriceItems(string priceCategory, string categoryName, string priceItemName, string custCode, bool dedicatedOnly, bool basicOnly, bool nullCustomerOnly = false, int? equipmentId = null, bool productsOnly = false, bool accessoriesOnly = false, bool managementList = false)
        {
            StringBuilder sql = new StringBuilder();
            List<ParamValuePair> parameters = new List<ParamValuePair>();

            sql.AppendLine("SELECT");
            if (nullCustomerOnly)
            {
                sql.AppendLine("    EXISTS (");
                sql.AppendLine("        SELECT 1 FROM PriceItemProcessRule mapping");
                sql.AppendLine("        INNER JOIN ProcessRule rule ON rule.RuleID = mapping.RuleID");
                sql.AppendLine("        WHERE mapping.PriceItemSeqNo = pi.SeqNo");
                sql.AppendLine("        AND mapping.IsActive = 1 AND rule.IsActive = 1");
                sql.AppendLine("    ) AS HasProcessRule,");
            }
            sql.AppendLine("    pi.SeqNo,");
            if (accessoriesOnly) sql.AppendLine("    pi.ItemType, pi.Material,");
            if (!managementList)
            {
                sql.AppendLine("    pi.CustCode,");
                sql.AppendLine("    c.CustName AS SpecialCustName,");
            }
            sql.AppendLine("    pi.PriceCategory,");
            sql.AppendLine("    pi.CategoryName,");
            sql.AppendLine("    pi.PriceItemName,");
            sql.AppendLine("    pi.ItemCode,");
            sql.AppendLine("    pi.SpecText,");
            sql.AppendLine("    pi.UnitName,");
            sql.AppendLine("    pi.BillingBasis,");
            if (!managementList)
            {
                sql.AppendLine("    price.PriceItemPriceId,");
                sql.AppendLine("    price.PriceName,");
                sql.AppendLine("    price.UnitPrice AS CurrentUnitPrice,");
                sql.AppendLine("    price.ApplyFrom,");
            }
            sql.AppendLine("    price.Remark");
            sql.AppendLine("FROM PriceItems pi");
            sql.AppendLine("LEFT JOIN ProductCategory pcParent");
            sql.AppendLine("    ON pcParent.Category = pi.PriceCategory");
            sql.AppendLine("    AND pcParent.ParentName IS NULL");
            sql.AppendLine("LEFT JOIN ProductCategory pcChild");
            sql.AppendLine("    ON pcChild.Category = pi.CategoryName");
            sql.AppendLine("    AND pcChild.ParentName = pi.PriceCategory");
            if (!managementList)
            {
                sql.AppendLine("LEFT JOIN Customers c");
                sql.AppendLine("    ON c.CustCode = pi.CustCode");
            }
            sql.AppendLine("LEFT JOIN PriceItemPrices price");
            sql.AppendLine("    ON price.PriceItemPriceId = (");
            sql.AppendLine("        SELECT p2.PriceItemPriceId");
            sql.AppendLine("        FROM PriceItemPrices p2");
            sql.AppendLine("        WHERE p2.PriceItemSeqNo = pi.SeqNo");
            sql.AppendLine("        AND p2.PricesGrade = 'BASE'");
            sql.AppendLine("        AND p2.ApplyFrom <= CURDATE()");
            sql.AppendLine("        AND (p2.EffectiveTo IS NULL OR p2.EffectiveTo >= CURDATE())");
            sql.AppendLine("        ORDER BY p2.ApplyFrom DESC, p2.PriceItemPriceId DESC");
            sql.AppendLine("        LIMIT 1");
            sql.AppendLine("    )");
            sql.AppendLine("WHERE pi.IsActive = 1");

            if (accessoriesOnly)
                sql.AppendLine("AND TRIM(pi.Material) IN ('부품', '구성품')");

            if (productsOnly || (accessoriesOnly && !basicOnly))
            {
                if (productsOnly) sql.AppendLine("AND pi.ItemType = 'PRODUCT'");
                sql.AppendLine("AND (pi.CustCode = @CustCode OR pi.CustCode IS NULL OR TRIM(pi.CustCode) = '')");
                parameters.Add(new ParamValuePair("@CustCode", (custCode ?? string.Empty).Trim()));
            }
            else if (nullCustomerOnly)
            {
                sql.AppendLine("AND pi.CustCode IS NULL");
            }
            else if (basicOnly)
            {
                sql.AppendLine("AND (pi.CustCode IS NULL OR pi.CustCode = '')");
            }
            else if (!string.IsNullOrWhiteSpace(custCode) && dedicatedOnly)
            {
                sql.AppendLine("AND pi.CustCode = @CustCode");
                parameters.Add(new ParamValuePair("@CustCode", custCode.Trim()));
            }

            AppendPriceItemSearch(sql, parameters, priceCategory, categoryName, priceItemName, equipmentId, productsOnly);
            sql.AppendLine("ORDER BY");
            sql.AppendLine("    pcParent.SortOrder IS NULL,");
            sql.AppendLine("    CAST(NULLIF(pcParent.SortOrder, '') AS UNSIGNED),");
            sql.AppendLine("    pi.PriceCategory,");
            sql.AppendLine("    pcChild.SortOrder IS NULL,");
            sql.AppendLine("    CAST(NULLIF(pcChild.SortOrder, '') AS UNSIGNED),");
            sql.AppendLine("    pi.CategoryName,");
            if (!managementList)
            {
                sql.AppendLine("    pi.CustCode IS NULL,");
                sql.AppendLine("    c.CustName,");
            }
            sql.AppendLine("    pi.ItemCode,");
            sql.AppendLine("    pi.PriceItemName");

            return DB.MySqlQueryRead(sql.ToString(), parameters.ToArray());
        }

        private static void AppendPriceItemSearch(StringBuilder sql, List<ParamValuePair> parameters, string priceCategory,
            string categoryName, string priceItemName, int? equipmentId, bool exactItemName)
        {
            if (!string.IsNullOrWhiteSpace(priceCategory))
            {
                sql.AppendLine("AND pi.PriceCategory = @PriceCategory");
                parameters.Add(new ParamValuePair("@PriceCategory", priceCategory.Trim()));
            }
            if (!string.IsNullOrWhiteSpace(categoryName))
            {
                sql.AppendLine("AND pi.CategoryName = @CategoryName");
                parameters.Add(new ParamValuePair("@CategoryName", categoryName.Trim()));
            }
            if (!string.IsNullOrWhiteSpace(priceItemName))
            {
                sql.AppendLine(exactItemName ? "AND pi.PriceItemName = @PriceItemName" : "AND pi.PriceItemName LIKE @PriceItemName");
                string itemName = priceItemName.Trim();
                parameters.Add(new ParamValuePair("@PriceItemName", exactItemName ? itemName : "%" + itemName + "%"));
            }
            AppendEquipmentFilter(sql, parameters, equipmentId);
        }

        public static DataTable GetPriceNames()
        {
            string sql = @"
SELECT
    PriceName,
    MAX(ApplyFrom) AS LastApplyFrom
FROM PriceItemPrices
WHERE PricesGrade = 'BASE'
AND PriceName IS NOT NULL
AND PriceName <> ''
GROUP BY PriceName
ORDER BY LastApplyFrom DESC, PriceName";

            return DB.MySqlQueryRead(sql, null);
        }

        public static DataRow GetLatestPriceByPriceName(string priceName)
        {
            string sql = @"
SELECT
    PriceName,
    UnitPrice,
    ApplyFrom,
    EffectiveTo,
    Remark
FROM PriceItemPrices
WHERE PricesGrade = 'BASE'
AND PriceName = @PriceName
ORDER BY ApplyFrom DESC, PriceItemPriceId DESC
LIMIT 1";

            DataTable dt = DB.MySqlQueryRead(sql, new[]
            {
                new ParamValuePair("@PriceName", priceName)
            });

            return dt.Rows.Count == 0 ? null : dt.Rows[0];
        }

        public static DataRow GetPriceItem(long seqNo)
        {
            string sql = @"
SELECT
    pi.SeqNo,
    pi.PriceCategory,
    pi.CategoryName,
    pi.PriceItemName,
    pi.ItemCode,
    pi.SpecText,
    pi.UnitName,
    pi.BillingBasis,
    pi.DefaultWidth,
    pi.DefaultHeight,
    pi.IsActive,
    price.PriceName,
    price.UnitPrice,
    price.ApplyFrom,
    price.Remark
FROM PriceItems pi
LEFT JOIN PriceItemPrices price
    ON price.PriceItemPriceId = (
        SELECT p2.PriceItemPriceId
        FROM PriceItemPrices p2
        WHERE p2.PriceItemSeqNo = pi.SeqNo
        AND p2.PricesGrade = 'BASE'
        ORDER BY p2.ApplyFrom DESC, p2.PriceItemPriceId DESC
        LIMIT 1
    )
WHERE pi.SeqNo = @SeqNo";

            DataTable dt = DB.MySqlQueryRead(sql, new[]
            {
                new ParamValuePair("@SeqNo", seqNo)
            });

            return dt.Rows.Count == 0 ? null : dt.Rows[0];
        }

        public static string GetNextItemCode(int year)
        {
            return GetNextItemCode(year, "PriceItems");
        }

        public static string GetNextPineTreeItemCode(int year, bool accessory = false)
        {
            return GetNextItemCode(year, GetPineTreeCatalogTable(accessory));
        }

        private static string GetNextItemCode(int year, string table)
        {
            string prefix = year.ToString("D4", System.Globalization.CultureInfo.InvariantCulture) + "-";
            string sql = $@"
SELECT COALESCE(MAX(CAST(RIGHT(ItemCode, 4) AS UNSIGNED)), 0)
FROM {table}
WHERE CHAR_LENGTH(ItemCode) = 9
AND ItemCode REGEXP @ItemCodePattern";

            object value = DB.Scalar(sql, new[]
            {
                new ParamValuePair("@ItemCodePattern", "^" + prefix + "[0-9]{4}$")
            });

            int maxNumber = Convert.ToInt32(value);
            if (maxNumber >= 9999)
            {
                throw new InvalidOperationException("올해의 품목코드 일련번호가 9999에 도달하여 자동할당할 수 없습니다.");
            }

            return prefix + (maxNumber + 1).ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static bool ExistsItemCode(string itemCode, long? exceptSeqNo)
        {
            return ExistsItemCode(itemCode, exceptSeqNo, "PriceItems");
        }

        public static bool ExistsPineTreeItemCode(string itemCode, long? exceptSeqNo, bool accessory = false)
        {
            return ExistsItemCode(itemCode, exceptSeqNo, GetPineTreeCatalogTable(accessory));
        }

        private static bool ExistsItemCode(string itemCode, long? exceptSeqNo, string table)
        {
            string sql = $@"
SELECT COUNT(*)
FROM {table}
WHERE ItemCode = @ItemCode";

            List<ParamValuePair> parameters = new List<ParamValuePair>
            {
                new ParamValuePair("@ItemCode", itemCode)
            };

            if (exceptSeqNo.HasValue)
            {
                sql += " AND SeqNo <> @SeqNo";
                parameters.Add(new ParamValuePair("@SeqNo", exceptSeqNo.Value));
            }

            object value = DB.Scalar(sql, parameters.ToArray());
            int count;
            if (value == null || value == DBNull.Value || !int.TryParse(value.ToString(), out count))
            {
                return false;
            }

            return count > 0;
        }

        public static long InsertPriceItem(
            string priceCategory,
            string categoryName,
            string priceItemName,
            string itemCode,
            string specText,
            string unitName,
            string billingBasis,
            decimal? defaultWidth,
            decimal? defaultHeight,
            bool isActive)
        {
            string sql = @"
INSERT INTO PriceItems
(
    PriceCategory,
    CategoryName,
    PriceItemName,
    NormalizedPriceItemName,
    ItemCode,
    SpecText,
    UnitName,
    BillingBasis,
    DefaultWidth,
    DefaultHeight,
    DefaultAreaPerQty,
    IsActive
)
VALUES
(
    @PriceCategory,
    @CategoryName,
    @PriceItemName,
    @NormalizedPriceItemName,
    @ItemCode,
    @SpecText,
    @UnitName,
    @BillingBasis,
    @DefaultWidth,
    @DefaultHeight,
    @DefaultAreaPerQty,
    @IsActive
);
SELECT LAST_INSERT_ID();";

            object value = DB.Scalar(sql, new[]
            {
                new ParamValuePair("@PriceCategory", priceCategory.Trim()),
                new ParamValuePair("@CategoryName", EmptyToNull(categoryName)),
                new ParamValuePair("@PriceItemName", priceItemName.Trim()),
                new ParamValuePair("@NormalizedPriceItemName", NormalizePriceItemName(priceItemName)),
                new ParamValuePair("@ItemCode", EmptyToNull(itemCode)),
                new ParamValuePair("@SpecText", EmptyToNull(specText)),
                new ParamValuePair("@UnitName", EmptyToNull(unitName)),
                new ParamValuePair("@BillingBasis", string.IsNullOrWhiteSpace(billingBasis) ? "AREA" : billingBasis.Trim()),
                new ParamValuePair("@DefaultWidth", defaultWidth),
                new ParamValuePair("@DefaultHeight", defaultHeight),
                new ParamValuePair("@DefaultAreaPerQty", GetDefaultAreaPerQty(defaultWidth, defaultHeight)),
                new ParamValuePair("@IsActive", isActive ? 1 : 0)
            });

            return Convert.ToInt64(value);
        }

        public static void UpdatePriceItem(
            long seqNo,
            string priceCategory,
            string categoryName,
            string priceItemName,
            string itemCode,
            string specText,
            string unitName,
            string billingBasis,
            decimal? defaultWidth,
            decimal? defaultHeight,
            bool isActive)
        {
            string sql = @"
UPDATE PriceItems
SET
    PriceCategory = @PriceCategory,
    CategoryName = @CategoryName,
    PriceItemName = @PriceItemName,
    NormalizedPriceItemName = @NormalizedPriceItemName,
    ItemCode = @ItemCode,
    SpecText = @SpecText,
    UnitName = @UnitName,
    BillingBasis = @BillingBasis,
    DefaultWidth = @DefaultWidth,
    DefaultHeight = @DefaultHeight,
    DefaultAreaPerQty = @DefaultAreaPerQty,
    IsActive = @IsActive
WHERE SeqNo = @SeqNo";

            DB.Execute(sql, new[]
            {
                new ParamValuePair("@SeqNo", seqNo),
                new ParamValuePair("@PriceCategory", priceCategory.Trim()),
                new ParamValuePair("@CategoryName", EmptyToNull(categoryName)),
                new ParamValuePair("@PriceItemName", priceItemName.Trim()),
                new ParamValuePair("@NormalizedPriceItemName", NormalizePriceItemName(priceItemName)),
                new ParamValuePair("@ItemCode", EmptyToNull(itemCode)),
                new ParamValuePair("@SpecText", EmptyToNull(specText)),
                new ParamValuePair("@UnitName", EmptyToNull(unitName)),
                new ParamValuePair("@BillingBasis", string.IsNullOrWhiteSpace(billingBasis) ? "AREA" : billingBasis.Trim()),
                new ParamValuePair("@DefaultWidth", defaultWidth),
                new ParamValuePair("@DefaultHeight", defaultHeight),
                new ParamValuePair("@DefaultAreaPerQty", GetDefaultAreaPerQty(defaultWidth, defaultHeight)),
                new ParamValuePair("@IsActive", isActive ? 1 : 0)
            });
        }

        public static void DeactivatePriceItems(IReadOnlyList<long> seqNos)
        {
            ExecutePriceItemRemoval("UPDATE PriceItems SET IsActive = 0 WHERE IsActive = 1 AND SeqNo IN (", seqNos);
        }

        public static void DeletePineTreeItems(IReadOnlyList<long> seqNos, bool accessory = false)
        {
            ExecutePriceItemRemoval($"DELETE FROM {GetPineTreeCatalogTable(accessory)} WHERE SeqNo IN (", seqNos);
        }

        private static void ExecutePriceItemRemoval(string sql, IReadOnlyList<long> seqNos)
        {
            if (seqNos.Count == 0) return;

            var parameterNames = new string[seqNos.Count];
            var parameters = new ParamValuePair[seqNos.Count];
            for (int index = 0; index < seqNos.Count; index++)
            {
                string parameterName = "@SeqNo" + index;
                parameterNames[index] = parameterName;
                parameters[index] = new ParamValuePair(parameterName, seqNos[index]);
            }

            DB.Execute(sql + string.Join(", ", parameterNames) + ")", parameters);
        }

        public static void InsertPriceItemPrice(long priceItemSeqNo, string priceName, decimal unitPrice, DateTime applyFrom, string remark)
        {
            string sql = @"
INSERT INTO PriceItemPrices
(
    PriceItemSeqNo,
    UnitPrice,
    Remark,
    ApplyFrom,
    PriceName,
    SourceRowNo
)
VALUES
(
    @PriceItemSeqNo,
    @UnitPrice,
    @Remark,
    @ApplyFrom,
    @PriceName,
    0
)
ON DUPLICATE KEY UPDATE
    UnitPrice = @UnitPrice,
    Remark = @Remark,
    PriceName = @PriceName";

            DB.Execute(sql, new[]
            {
                new ParamValuePair("@PriceItemSeqNo", priceItemSeqNo),
                new ParamValuePair("@UnitPrice", unitPrice),
                new ParamValuePair("@Remark", EmptyToNull(remark)),
                new ParamValuePair("@ApplyFrom", applyFrom.Date),
                new ParamValuePair("@PriceName", priceName.Trim())
            });
        }

        public static DedicatedPriceItemSaveResult InsertDedicatedPriceItem(
            string custCode,
            string priceCategory,
            string categoryName,
            string priceItemName,
            string baseItemCode,
            string specText,
            string unitName,
            string billingBasis,
            decimal? defaultWidth,
            decimal? defaultHeight,
            string priceName,
            decimal unitPrice,
            DateTime applyFrom,
            string remark)
        {
            DedicatedPriceItemSaveResult result;
            using (MySqlConnection conn = DB.CreateConnection())
            {
                conn.Open();
                using (MySqlTransaction transaction = conn.BeginTransaction())
                {
                    try
                    {
                        string dedicatedItemCode = CreateDedicatedItemCode(conn, transaction, baseItemCode, custCode);
                        long priceItemSeqNo = InsertDedicatedPriceItem(conn, transaction, custCode, priceCategory, categoryName, priceItemName, dedicatedItemCode, specText, unitName, billingBasis, defaultWidth, defaultHeight);
                        long priceItemPriceId = InsertDedicatedPriceItemPrice(conn, transaction, priceItemSeqNo, priceName, unitPrice, applyFrom, remark);
                        transaction.Commit();

                        result = new DedicatedPriceItemSaveResult
                        {
                            PriceItemSeqNo = priceItemSeqNo,
                            PriceItemPriceId = priceItemPriceId,
                            ItemCode = dedicatedItemCode
                        };
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }

            // 저장이 확정되고 연결이 해제된 뒤에 화면에 변경을 알립니다.
            DedicatedPriceItemSaved?.Invoke(null, EventArgs.Empty);
            return result;
        }

        private static long InsertDedicatedPriceItem(
            MySqlConnection conn,
            MySqlTransaction transaction,
            string custCode,
            string priceCategory,
            string categoryName,
            string priceItemName,
            string itemCode,
            string specText,
            string unitName,
            string billingBasis,
            decimal? defaultWidth,
            decimal? defaultHeight)
        {
            string sql = @"
INSERT INTO PriceItems
(
    CustCode,
    PriceCategory,
    CategoryName,
    PriceItemName,
    NormalizedPriceItemName,
    ItemCode,
    SpecText,
    UnitName,
    BillingBasis,
    DefaultWidth,
    DefaultHeight,
    DefaultAreaPerQty,
    IsActive
)
VALUES
(
    @CustCode,
    @PriceCategory,
    @CategoryName,
    @PriceItemName,
    @NormalizedPriceItemName,
    @ItemCode,
    @SpecText,
    @UnitName,
    @BillingBasis,
    @DefaultWidth,
    @DefaultHeight,
    @DefaultAreaPerQty,
    1
);
SELECT LAST_INSERT_ID();";

            object value = Scalar(conn, transaction, sql, new[]
            {
                new ParamValuePair("@CustCode", custCode),
                new ParamValuePair("@PriceCategory", priceCategory.Trim()),
                new ParamValuePair("@CategoryName", EmptyToNull(categoryName)),
                new ParamValuePair("@PriceItemName", priceItemName.Trim()),
                new ParamValuePair("@NormalizedPriceItemName", NormalizePriceItemName(priceItemName)),
                new ParamValuePair("@ItemCode", EmptyToNull(itemCode)),
                new ParamValuePair("@SpecText", EmptyToNull(specText)),
                new ParamValuePair("@UnitName", EmptyToNull(unitName)),
                new ParamValuePair("@BillingBasis", string.IsNullOrWhiteSpace(billingBasis) ? "AREA" : billingBasis.Trim()),
                new ParamValuePair("@DefaultWidth", defaultWidth),
                new ParamValuePair("@DefaultHeight", defaultHeight),
                new ParamValuePair("@DefaultAreaPerQty", GetDefaultAreaPerQty(defaultWidth, defaultHeight))
            });

            return Convert.ToInt64(value);
        }

        private static long InsertDedicatedPriceItemPrice(
            MySqlConnection conn,
            MySqlTransaction transaction,
            long priceItemSeqNo,
            string priceName,
            decimal unitPrice,
            DateTime applyFrom,
            string remark)
        {
            string sql = @"
INSERT INTO PriceItemPrices
(
    PriceItemSeqNo,
    UnitPrice,
    Remark,
    ApplyFrom,
    PriceName,
    SourceRowNo
)
VALUES
(
    @PriceItemSeqNo,
    @UnitPrice,
    @Remark,
    @ApplyFrom,
    @PriceName,
    0
);
SELECT LAST_INSERT_ID();";

            object value = Scalar(conn, transaction, sql, new[]
            {
                new ParamValuePair("@PriceItemSeqNo", priceItemSeqNo),
                new ParamValuePair("@UnitPrice", unitPrice),
                new ParamValuePair("@Remark", EmptyToNull(remark)),
                new ParamValuePair("@ApplyFrom", applyFrom.Date),
                new ParamValuePair("@PriceName", string.IsNullOrWhiteSpace(priceName) ? "거래처 전용 단가표" : priceName.Trim())
            });

            return Convert.ToInt64(value);
        }

        private static string CreateDedicatedItemCode(MySqlConnection conn, MySqlTransaction transaction, string baseItemCode, string custCode)
        {
            string baseCode = string.IsNullOrWhiteSpace(baseItemCode) ? "ITEM" : baseItemCode.Trim();
            string normalizedCustCode = string.IsNullOrWhiteSpace(custCode) ? "CUST" : custCode.Trim();
            string prefix = baseCode + "-" + normalizedCustCode;
            string candidate = TruncateItemCode(prefix);
            int suffix = 2;

            while (ItemCodeExists(conn, transaction, candidate))
            {
                string suffixText = "-" + suffix.ToString();
                candidate = TruncateItemCode(prefix, suffixText);
                suffix++;
            }

            return candidate;
        }

        private static string TruncateItemCode(string itemCode)
        {
            if (string.IsNullOrWhiteSpace(itemCode))
            {
                return string.Empty;
            }

            return itemCode.Length <= 50 ? itemCode : itemCode.Substring(0, 50);
        }

        private static string TruncateItemCode(string itemCode, string suffix)
        {
            string value = itemCode ?? string.Empty;
            string tail = suffix ?? string.Empty;
            int maxPrefixLength = Math.Max(0, 50 - tail.Length);

            if (value.Length > maxPrefixLength)
            {
                value = value.Substring(0, maxPrefixLength);
            }

            return value + tail;
        }

        private static bool ItemCodeExists(MySqlConnection conn, MySqlTransaction transaction, string itemCode)
        {
            object value = Scalar(conn, transaction, @"
SELECT COUNT(*)
FROM PriceItems
WHERE ItemCode = @ItemCode", new[]
            {
                new ParamValuePair("@ItemCode", itemCode)
            });

            int count;
            return value != null && value != DBNull.Value && int.TryParse(value.ToString(), out count) && count > 0;
        }

        private static object Scalar(MySqlConnection conn, MySqlTransaction transaction, string sql, ParamValuePair[] parameters)
        {
            using (MySqlCommand cmd = new MySqlCommand(sql, conn, transaction))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteScalar();
            }
        }

        private static void AddParameters(MySqlCommand cmd, ParamValuePair[] parameters)
        {
            foreach (ParamValuePair parameter in parameters)
            {
                cmd.Parameters.AddWithValue(parameter.ParameterName, parameter.Value ?? DBNull.Value);
            }
        }

        private static object EmptyToNull(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static string NormalizePriceItemName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return value.Trim().Replace(" ", string.Empty).ToLowerInvariant();
        }

        private static object GetDefaultAreaPerQty(decimal? defaultWidth, decimal? defaultHeight)
        {
            if (!defaultWidth.HasValue || !defaultHeight.HasValue || defaultWidth.Value <= 0 || defaultHeight.Value <= 0)
            {
                return null;
            }

            return decimal.Round(defaultWidth.Value * defaultHeight.Value / 1000000M, 4);
        }
    }
}
