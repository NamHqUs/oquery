-- Q26 setup: Sales totals by year, quarter, month, and grand total using ROLLUP
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
GO
CREATE TABLE dbo.Sales (
    SaleId   int            NOT NULL PRIMARY KEY,
    SaleDate date           NOT NULL,
    Amount   decimal(10, 2) NOT NULL
);
INSERT INTO dbo.Sales (SaleId, SaleDate, Amount) VALUES
(1, '2023-11-05', 100), (2, '2023-11-20', 50), (3, '2023-12-10', 200),
(4, '2024-01-15', 300), (5, '2024-04-02', 150), (6, '2024-04-20', 75),
(7, '2024-04-30', 25);
GO
