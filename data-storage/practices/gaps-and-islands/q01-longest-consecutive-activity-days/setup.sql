-- Q01 setup: Longest consecutive activity days per employee
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Activity;
GO
CREATE TABLE dbo.Activity (
    EmployeeId   int  NOT NULL,
    ActivityDate date NOT NULL
);
INSERT INTO dbo.Activity (EmployeeId, ActivityDate) VALUES
(1, '2024-01-01'), (1, '2024-01-02'), (1, '2024-01-03'), (1, '2024-01-03'),
(1, '2024-01-05'), (1, '2024-01-06'), (1, '2024-01-07'), (1, '2024-01-08'),
(2, '2024-01-10'), (2, '2024-01-11'),
(3, '2024-01-01');
GO
