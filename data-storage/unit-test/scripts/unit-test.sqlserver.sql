CREATE TABLE dbo.[User] (
    [Id] INTEGER IDENTITY(1,1) PRIMARY KEY,
    [ManagerId] INTEGER,
    [SchoolId] INTEGER,
    [Name] NVARCHAR(255),
    [Age] INTEGER,
    [Birthday] DATETIME,
    [IsMale] BIT
);

CREATE TABLE dbo.[School] (
    [Id] INTEGER PRIMARY KEY,
    [Name] NVARCHAR(255),
    [Address] NVARCHAR(255)
);

SET IDENTITY_INSERT dbo.[User] ON;
INSERT INTO dbo.[User] ([Id], [ManagerId], [SchoolId], [Name], [Age], [Birthday], [IsMale]) VALUES
    (1, NULL, 1, 'Alice', 45, '1993-01-01', 0),
    (2, 1, 1, 'Bob', 31, '1998-02-02', 1),
    (3, 1, 2, 'Charlie', 28, '1995-03-03', 1),
    (4, 2, 2, 'David', 35, '1988-04-04', 1),
    (5, 4, 3, 'Eve', 22, '2001-05-05', 0),
    (6, 4, 3, 'Frank', 27, '1996-06-06', 1);
SET IDENTITY_INSERT dbo.[User] OFF;
INSERT INTO dbo.[School] ([Id], [Name], [Address]) VALUES
    (1, 'School A', 'Address A'),
    (2, 'School B', 'Address B'),
    (3, 'School C', 'Address C'),
    (4, 'School D', 'Address D'),
    (5, 'School E', 'Address E');

CREATE TABLE dbo.[Products] (
    [Id] INTEGER PRIMARY KEY,
    [Name] NVARCHAR(255) NOT NULL
);

CREATE TABLE dbo.[OrderItems] (
    [Id] INTEGER PRIMARY KEY,
    [ProductId] INTEGER NOT NULL,
    [DiscountAmount] INTEGER NOT NULL
);

CREATE TABLE dbo.[Customers] (
    [Id] INTEGER PRIMARY KEY,
    [FirstName] NVARCHAR(255) NOT NULL
);

CREATE TABLE dbo.[Orders] (
    [Id] INTEGER PRIMARY KEY,
    [UserId] INTEGER NOT NULL,
    [Status] NVARCHAR(255) NOT NULL
);

CREATE TABLE dbo.[BoundedProbe] (
    [Id] INTEGER PRIMARY KEY,
    [Name] NVARCHAR(255)
);

CREATE TABLE dbo.[BoundedProbeOverLimit] (
    [Id] INTEGER PRIMARY KEY,
    [Name] NVARCHAR(255)
);

INSERT INTO dbo.[Products] ([Id], [Name]) VALUES
    (1, 'abc'),
    (2, 'abc'),
    (3, 'xyz'),
    (4, 'abc');

-- Product 1 has 3 items, product 2 has 2, product 3 has 1, product 4 has 4.
INSERT INTO dbo.[OrderItems] ([Id], [ProductId], [DiscountAmount]) VALUES
    (10, 1, 150), (11, 1, 50), (12, 1, 200),
    (20, 2, 10), (21, 2, 20),
    (30, 3, 500),
    (40, 4, 120), (41, 4, 130), (42, 4, 140), (43, 4, 0);

INSERT INTO dbo.[Customers] ([Id], [FirstName]) VALUES
    (1, 'Alice'),
    (2, 'Bob'),
    (3, 'Carol'),
    (4, 'Dan');

INSERT INTO dbo.[Orders] ([Id], [UserId], [Status]) VALUES
    (10, 1, 'Open'),
    (11, 1, 'Closed'),
    (12, 2, 'Closed'),
    (13, 4, 'Open');

CREATE TABLE dbo.[DateSamples] (
    [Id] INTEGER PRIMARY KEY,
    [OrderDate] DATETIME
);

CREATE TABLE dbo.[StaffMembers] (
    [Id] INTEGER PRIMARY KEY,
    [FirstName] NVARCHAR(255),
    [ManagerId] INTEGER,
    [HireDate] DATETIME
);

INSERT INTO dbo.[DateSamples] ([Id], [OrderDate]) VALUES
    (1, '2024-01-31'),
    (2, '2024-02-29'),
    (3, '2023-03-31'),
    (4, '2024-08-30'),
    (5, '2025-12-31'),
    (6, '2025-04-15');

-- Frank (6) reports to himself, so the self-join matches his own row with equal hire dates.
INSERT INTO dbo.[StaffMembers] ([Id], [FirstName], [ManagerId], [HireDate]) VALUES
    (1, 'Alice', NULL, '2015-03-10'),
    (2, 'Bob', 1, '2016-06-01'),
    (3, 'Charlie', 1, '2014-01-15'),
    (4, 'Dana', 2, '2017-09-30'),
    (5, 'Evan', 2, '2015-07-20'),
    (6, 'Frank', 6, '2019-02-28');

WITH seq(x) AS (
    SELECT 1
    UNION ALL
    SELECT x + 1 FROM seq WHERE x < 1000
)
INSERT INTO dbo.[BoundedProbe] ([Id], [Name])
SELECT x, CAST(x AS NVARCHAR(20)) FROM seq
OPTION (MAXRECURSION 0);

WITH seq(x) AS (
    SELECT 1
    UNION ALL
    SELECT x + 1 FROM seq WHERE x < 1001
)
INSERT INTO dbo.[BoundedProbeOverLimit] ([Id], [Name])
SELECT x, CAST(x AS NVARCHAR(20)) FROM seq
OPTION (MAXRECURSION 0);
