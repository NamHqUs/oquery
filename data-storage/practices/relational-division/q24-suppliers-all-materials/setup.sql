-- Q24 setup: Suppliers who can provide ALL required materials for a project
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.SupplierMaterials;
DROP TABLE IF EXISTS dbo.ProjectMaterials;
GO
CREATE TABLE dbo.ProjectMaterials (
    ProjectId  int NOT NULL,
    MaterialId int NOT NULL
);
CREATE TABLE dbo.SupplierMaterials (
    SupplierId int NOT NULL,
    MaterialId int NOT NULL,
    IsActive   bit NOT NULL  -- 0 = discontinued or not currently offered
);
INSERT INTO dbo.ProjectMaterials (ProjectId, MaterialId) VALUES
(1, 1), (1, 2), (1, 3), (1, 4),
(1, 1),                         -- duplicate requirement row
(2, 2);
INSERT INTO dbo.SupplierMaterials (SupplierId, MaterialId, IsActive) VALUES
(1, 1, 1), (1, 2, 1), (1, 3, 1), (1, 4, 1),   -- supplier 1: all active
(2, 1, 1), (2, 2, 1), (2, 3, 1),              -- supplier 2: missing material 4
(3, 1, 1), (3, 2, 1), (3, 3, 1), (3, 4, 0),   -- supplier 3: material 4 inactive
(4, 1, 1), (4, 1, 1), (4, 2, 1), (4, 3, 1), (4, 4, 1);  -- supplier 4: all active, duplicates
GO
