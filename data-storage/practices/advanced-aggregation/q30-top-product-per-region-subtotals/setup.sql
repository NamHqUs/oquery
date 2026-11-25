-- Q30 setup: Top-selling product per region with category subtotals
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
DROP TABLE IF EXISTS dbo.Products;
GO
CREATE TABLE dbo.Products (
    ProductId   int          NOT NULL PRIMARY KEY,
    ProductName nvarchar(50) NOT NULL,
    CategoryId  int          NOT NULL
);
CREATE TABLE dbo.Sales (
    SaleId    int            NOT NULL PRIMARY KEY,
    RegionId  int            NOT NULL,
    ProductId int            NOT NULL,
    Quantity  int            NOT NULL,
    Amount    decimal(12, 2) NOT NULL
);
INSERT INTO dbo.Products (ProductId, ProductName, CategoryId) VALUES
(1, N'Laptop', 1), (2, N'Mouse', 1),
(3, N'Office Suite', 2), (4, N'Support Plan', 2);
INSERT INTO dbo.Sales (SaleId, RegionId, ProductId, Quantity, Amount) VALUES
-- Region 1
(1, 1, 1, 1, 600), (2, 1, 1, 1, 400),
(3, 1, 2, 3, 150),
(4, 1, 3, 2, 300),
(5, 1, 4, 3, 300),
-- Region 2
(6, 2, 2, 10, 500),
(7, 2, 3, 1, 100),
(8, 2, 4, 1, 50);
GO
