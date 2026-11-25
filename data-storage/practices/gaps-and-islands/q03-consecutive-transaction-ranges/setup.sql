-- Q03 setup: Group consecutive transaction IDs into ranges
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Transactions;
GO
CREATE TABLE dbo.Transactions (
    TransactionId int NOT NULL
);
INSERT INTO dbo.Transactions (TransactionId) VALUES
(100), (101), (102), (101), (105), (106), (110), (111), (112), (113);
GO
