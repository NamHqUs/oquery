-- Q29 setup: Department sales compared with regional and company totals
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Sales;
GO
CREATE TABLE dbo.Sales (
    SaleId       int            NOT NULL PRIMARY KEY,
    DepartmentId int            NOT NULL,
    RegionId     int            NOT NULL,
    Amount       decimal(12, 2) NOT NULL
);
INSERT INTO dbo.Sales (SaleId, DepartmentId, RegionId, Amount) VALUES
(1, 10, 1, 1000), (2, 10, 1, 500),
(3, 20, 1, 2000),
(4, 10, 2, 800),
(5, 30, 2, 1200), (6, 30, 2, 300);
GO
