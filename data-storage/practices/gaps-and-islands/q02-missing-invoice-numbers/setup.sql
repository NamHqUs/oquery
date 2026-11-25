-- Q02 setup: Missing invoice numbers in a sequence
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Invoices;
GO
CREATE TABLE dbo.Invoices (
    InvoiceNo int NOT NULL
);
INSERT INTO dbo.Invoices (InvoiceNo) VALUES
(1), (2), (3), (3), (5), (6), (9), (10);
GO
