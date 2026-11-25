-- Q10 setup: Running totals and when cumulative sales exceed a target
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
GO
CREATE TABLE dbo.Sales (
    SaleId   int            NOT NULL,
    SaleDate date           NOT NULL,
    Amount   decimal(10, 2) NOT NULL
);
INSERT INTO dbo.Sales (SaleId, SaleDate, Amount) VALUES
(1, '2024-01-01', 300), (2, '2024-01-02', 250), (3, '2024-01-03', 400),
(4, '2024-01-04', 200), (5, '2024-01-05', 100), (6, '2024-01-06', 50);
GO
