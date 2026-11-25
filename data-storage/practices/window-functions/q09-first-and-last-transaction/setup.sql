-- Q09 setup: First and last transaction per customer (ties broken by TransactionId)
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Transactions;
GO
CREATE TABLE dbo.Transactions (
    TransactionId   int            NOT NULL,
    CustomerId      int            NOT NULL,
    TransactionDate date           NOT NULL,
    Amount          decimal(10, 2) NOT NULL
);
INSERT INTO dbo.Transactions (TransactionId, CustomerId, TransactionDate, Amount) VALUES
(1, 1, '2024-01-05', 25.00),
(2, 1, '2024-01-05', 40.00),
(3, 1, '2024-03-10', 15.00),
(4, 2, '2024-02-01', 99.00),
(5, 3, '2024-01-10', 10.00),
(6, 3, '2024-02-20', 20.00),
(7, 3, '2024-02-20', 30.00);
GO
