-- Q05 setup: Periods when inventory quantity remained unchanged
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.InventorySnapshots;
GO
CREATE TABLE dbo.InventorySnapshots (
    ProductId    int  NOT NULL,
    SnapshotDate date NOT NULL,
    Quantity     int  NULL
);
INSERT INTO dbo.InventorySnapshots (ProductId, SnapshotDate, Quantity) VALUES
(1, '2024-01-01', 50), (1, '2024-01-02', 50),
(1, '2024-01-03', 45), (1, '2024-01-04', 45), (1, '2024-01-05', 45),
(1, '2024-01-06', NULL), (1, '2024-01-07', NULL),
(1, '2024-01-08', 50),
(2, '2024-01-01', 10), (2, '2024-01-02', 10), (2, '2024-01-03', 10);
GO
