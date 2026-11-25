-- Q08 setup: Customers whose spending rose three consecutive months
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Purchases;
GO
CREATE TABLE dbo.Purchases (
    PurchaseId   int           NOT NULL,
    CustomerId   int           NOT NULL,
    PurchaseDate date          NOT NULL,
    Amount       decimal(10, 2) NOT NULL
);
INSERT INTO dbo.Purchases (PurchaseId, CustomerId, PurchaseDate, Amount) VALUES
-- Customer 1: Jan 100 -> Feb 150 -> Mar 200 -> Apr 260 (three increases)
(1, 1, '2024-01-05', 60), (2, 1, '2024-01-20', 40), (3, 1, '2024-02-10', 150),
(4, 1, '2024-03-15', 200), (5, 1, '2024-04-02', 260),
-- Customer 2: Jan 100 -> Feb 150 -> Mar 140 (drop) -> Apr 200
(6, 2, '2024-01-10', 100), (7, 2, '2024-02-10', 150), (8, 2, '2024-03-03', 140), (9, 2, '2024-04-01', 200),
-- Customer 3: March missing, so the April increase is not consecutive
(10, 3, '2024-01-05', 50), (11, 3, '2024-02-05', 60), (12, 3, '2024-04-05', 90);
GO
