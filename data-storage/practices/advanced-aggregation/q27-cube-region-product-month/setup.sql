-- Q27 setup: Regional, product, and monthly sales combinations using CUBE
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
GO
CREATE TABLE dbo.Sales (
    SaleId    int            NOT NULL PRIMARY KEY,
    Region    varchar(10)    NOT NULL,
    Product   varchar(10)    NOT NULL,
    SaleMonth tinyint        NOT NULL,
    Amount    decimal(10, 2) NOT NULL
);
INSERT INTO dbo.Sales (SaleId, Region, Product, SaleMonth, Amount) VALUES
(1, 'East', 'A', 1, 100),
(2, 'East', 'A', 2, 150),
(3, 'East', 'B', 1, 80),
(4, 'West', 'A', 1, 120),
(5, 'West', 'B', 2, 60),
(6, 'West', 'B', 2, 40);   -- two sales in the same cell
GO
