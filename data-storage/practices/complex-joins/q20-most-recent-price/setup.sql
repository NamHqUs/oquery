-- Q20 setup: Match each transaction to the most recent applicable price
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
DROP TABLE IF EXISTS dbo.PriceHistory;
GO
CREATE TABLE dbo.PriceHistory (
    PriceId       int           NOT NULL PRIMARY KEY,
    ProductId     int           NOT NULL,
    EffectiveDate date          NOT NULL,
    Price         decimal(10, 2) NOT NULL
);
CREATE TABLE dbo.Sales (
    SaleId    int  NOT NULL PRIMARY KEY,
    ProductId int  NOT NULL,
    SaleDate  date NOT NULL,
    Quantity  int  NOT NULL
);
INSERT INTO dbo.PriceHistory (PriceId, ProductId, EffectiveDate, Price) VALUES
(1, 1, '2024-01-01', 10.00),
(2, 1, '2024-03-01', 12.00),
(3, 1, '2024-03-01', 13.00),  -- same effective date as PriceId 2: higher PriceId wins
(4, 2, '2024-02-01', 20.00);
INSERT INTO dbo.Sales (SaleId, ProductId, SaleDate, Quantity) VALUES
(1, 1, '2023-12-15', 1),  -- before any price: no applicable price
(2, 1, '2024-02-10', 2),
(3, 1, '2024-03-01', 1),
(4, 1, '2024-05-05', 4),
(5, 2, '2024-01-15', 3),  -- before product 2's first price: no applicable price
(6, 2, '2024-02-01', 1);
GO
