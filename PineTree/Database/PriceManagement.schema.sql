ALTER TABLE PriceItemPrices
    ADD COLUMN IF NOT EXISTS PricesGrade VARCHAR(4) NOT NULL DEFAULT 'BASE'
        CHECK (PricesGrade IN ('BASE', 'A', 'B', 'C')) AFTER PriceItemSeqNo,
    ADD UNIQUE INDEX IF NOT EXISTS UX_PriceItemPrices_ItemGradeApplyFrom
        (PriceItemSeqNo, PricesGrade, ApplyFrom),
    DROP INDEX IF EXISTS UX_PriceItemPrices_ItemApplyFrom;

CREATE TABLE IF NOT EXISTS CustomerPriceItemGrades (
    CustCode VARCHAR(50) NOT NULL,
    PriceItemSeqNo BIGINT NOT NULL,
    PricesGrade VARCHAR(4) NOT NULL CHECK (PricesGrade IN ('A', 'B', 'C')),
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (CustCode, PriceItemSeqNo),
    KEY IX_CustomerPriceItemGrades_PriceItem (PriceItemSeqNo),
    CONSTRAINT FK_CustomerPriceItemGrades_Customer FOREIGN KEY (CustCode) REFERENCES Customers (CustCode),
    CONSTRAINT FK_CustomerPriceItemGrades_PriceItem FOREIGN KEY (PriceItemSeqNo) REFERENCES PriceItems (SeqNo)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
