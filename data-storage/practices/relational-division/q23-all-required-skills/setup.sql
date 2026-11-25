-- Q23 setup: Employees who possess ALL required skills for a position
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.EmployeeSkills;
DROP TABLE IF EXISTS dbo.PositionSkills;
DROP TABLE IF EXISTS dbo.Positions;
GO
CREATE TABLE dbo.Positions (
    PositionId int          NOT NULL PRIMARY KEY,
    Title      nvarchar(50) NOT NULL
);
CREATE TABLE dbo.PositionSkills (
    PositionId int NOT NULL,
    SkillId    int NOT NULL,
    PRIMARY KEY (PositionId, SkillId)
);
CREATE TABLE dbo.EmployeeSkills (
    EmployeeId int NOT NULL,
    SkillId    int NOT NULL
);
INSERT INTO dbo.Positions (PositionId, Title) VALUES
(10, N'Data Engineer'), (20, N'Analyst');
-- Skills: 1 = SQL, 2 = Python, 3 = Spark, 4 = Excel, 5 = Azure
INSERT INTO dbo.PositionSkills (PositionId, SkillId) VALUES
(10, 1), (10, 2), (10, 3),   -- Data Engineer requires SQL, Python, Spark
(20, 1), (20, 4);            -- Analyst requires SQL, Excel
INSERT INTO dbo.EmployeeSkills (EmployeeId, SkillId) VALUES
(1, 1), (1, 2), (1, 3), (1, 5),   -- has all three + extra skill
(2, 1), (2, 2),                    -- missing Spark
(3, 1), (3, 2), (3, 3), (3, 1), (3, 3);  -- all three, with duplicates
GO
