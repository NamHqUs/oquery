-- Q07 setup: 3-month moving average of sales
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.MonthlySales;
GO
CREATE TABLE dbo.MonthlySales (
    Region     varchar(20)   NOT NULL,
    SalesMonth date          NOT NULL,
    Amount     decimal(12, 2) NOT NULL
);
INSERT INTO dbo.MonthlySales (Region, SalesMonth, Amount) VALUES
('East', '2024-01-01', 100), ('East', '2024-02-01', 200), ('East', '2024-03-01', 300),
('East', '2024-04-01', 150), ('East', '2024-05-01', 250),
('West', '2024-01-01',  80), ('West', '2024-02-01', 120), ('West', '2024-03-01',  90),
('West', '2024-04-01', 110), ('West', '2024-05-01', 130);
GO
