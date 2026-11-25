-- Q04 setup: Employees who worked at least 5 consecutive days
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.DailyLogs;
GO
CREATE TABLE dbo.DailyLogs (
    EmployeeId int           NOT NULL,
    WorkDate   date          NOT NULL,
    Hours      decimal(4, 2) NULL
);
INSERT INTO dbo.DailyLogs (EmployeeId, WorkDate, Hours) VALUES
-- Employee 1: 5 worked days, one duplicate row, one zero-hour day after
(1, '2024-01-01', 8), (1, '2024-01-02', 8), (1, '2024-01-03', 8), (1, '2024-01-03', 8),
(1, '2024-01-04', 8), (1, '2024-01-05', 8), (1, '2024-01-06', 0),
-- Employee 2: only 4 consecutive worked days
(2, '2024-01-01', 8), (2, '2024-01-02', 8), (2, '2024-01-03', 8), (2, '2024-01-04', 8),
-- Employee 3: NULL hours breaks the first run; second run has 5 days
(3, '2024-01-01', 8), (3, '2024-01-02', 8), (3, '2024-01-03', 8), (3, '2024-01-04', NULL),
(3, '2024-01-05', 8), (3, '2024-01-06', 8), (3, '2024-01-07', 8), (3, '2024-01-08', 8), (3, '2024-01-09', 8);
GO
