CREATE TABLE IF NOT EXISTS public."User" (
    "Id" INTEGER PRIMARY KEY,
    "ManagerId" INTEGER,
    "SchoolId" INTEGER,
    "Name" VARCHAR(255),
    "Age" INTEGER,
    "Birthday" TIMESTAMP,
    "IsMale" BOOLEAN
);

CREATE TABLE IF NOT EXISTS public."School" (
    "Id" INTEGER PRIMARY KEY,
    "Name" VARCHAR(255),
    "Address" VARCHAR(255)
);

INSERT INTO public."User" ("Id", "ManagerId", "SchoolId", "Name", "Age", "Birthday", "IsMale")
VALUES
    (1, NULL, 1, 'Alice', 45, '1993-01-01', FALSE),
    (2, 1, 1, 'Bob', 31, '1998-02-02', TRUE),
    (3, 1, 2, 'Charlie', 28, '1995-03-03', TRUE),
    (4, 2, 2, 'David', 35, '1988-04-04', TRUE),
    (5, 4, 3, 'Eve', 22, '2001-05-05', FALSE),
    (6, 4, 3, 'Frank', 27, '1996-06-06', TRUE)
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO public."School" ("Id", "Name", "Address")
VALUES
    (1, 'School A', 'Address A'),
    (2, 'School B', 'Address B'),
    (3, 'School C', 'Address C'),
    (4, 'School D', 'Address D'),
    (5, 'School E', 'Address E')
ON CONFLICT ("Id") DO NOTHING;

CREATE TABLE IF NOT EXISTS public."Products" (
    "Id" INTEGER PRIMARY KEY,
    "Name" VARCHAR(255) NOT NULL
);

CREATE TABLE IF NOT EXISTS public."OrderItems" (
    "Id" INTEGER PRIMARY KEY,
    "ProductId" INTEGER NOT NULL,
    "DiscountAmount" INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS public."Customers" (
    "Id" INTEGER PRIMARY KEY,
    "FirstName" VARCHAR(255) NOT NULL
);

CREATE TABLE IF NOT EXISTS public."Orders" (
    "Id" INTEGER PRIMARY KEY,
    "UserId" INTEGER NOT NULL,
    "Status" VARCHAR(255) NOT NULL
);

CREATE TABLE IF NOT EXISTS public."BoundedProbe" (
    "Id" INTEGER PRIMARY KEY,
    "Name" VARCHAR(255)
);

CREATE TABLE IF NOT EXISTS public."BoundedProbeOverLimit" (
    "Id" INTEGER PRIMARY KEY,
    "Name" VARCHAR(255)
);

INSERT INTO public."Products" ("Id", "Name")
VALUES
    (1, 'abc'),
    (2, 'abc'),
    (3, 'xyz'),
    (4, 'abc')
ON CONFLICT ("Id") DO NOTHING;

-- Product 1 has 3 items, product 2 has 2, product 3 has 1, product 4 has 4.
INSERT INTO public."OrderItems" ("Id", "ProductId", "DiscountAmount")
VALUES
    (10, 1, 150), (11, 1, 50), (12, 1, 200),
    (20, 2, 10), (21, 2, 20),
    (30, 3, 500),
    (40, 4, 120), (41, 4, 130), (42, 4, 140), (43, 4, 0)
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO public."Customers" ("Id", "FirstName")
VALUES
    (1, 'Alice'),
    (2, 'Bob'),
    (3, 'Carol'),
    (4, 'Dan')
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO public."Orders" ("Id", "UserId", "Status")
VALUES
    (10, 1, 'Open'),
    (11, 1, 'Closed'),
    (12, 2, 'Closed'),
    (13, 4, 'Open')
ON CONFLICT ("Id") DO NOTHING;

CREATE TABLE IF NOT EXISTS public."DateSamples" (
    "Id" INTEGER PRIMARY KEY,
    "OrderDate" TIMESTAMP
);

CREATE TABLE IF NOT EXISTS public."StaffMembers" (
    "Id" INTEGER PRIMARY KEY,
    "FirstName" VARCHAR(255),
    "ManagerId" INTEGER,
    "HireDate" TIMESTAMP
);

INSERT INTO public."DateSamples" ("Id", "OrderDate")
VALUES
    (1, '2024-01-31'),
    (2, '2024-02-29'),
    (3, '2023-03-31'),
    (4, '2024-08-30'),
    (5, '2025-12-31'),
    (6, '2025-04-15')
ON CONFLICT ("Id") DO NOTHING;

-- Frank (6) reports to himself, so the self-join matches his own row with equal hire dates.
INSERT INTO public."StaffMembers" ("Id", "FirstName", "ManagerId", "HireDate")
VALUES
    (1, 'Alice', NULL, '2015-03-10'),
    (2, 'Bob', 1, '2016-06-01'),
    (3, 'Charlie', 1, '2014-01-15'),
    (4, 'Dana', 2, '2017-09-30'),
    (5, 'Evan', 2, '2015-07-20'),
    (6, 'Frank', 6, '2019-02-28')
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO public."BoundedProbe" ("Id", "Name")
SELECT x, x::text FROM generate_series(1, 1000) AS x
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO public."BoundedProbeOverLimit" ("Id", "Name")
SELECT x, x::text FROM generate_series(1, 1001) AS x
ON CONFLICT ("Id") DO NOTHING;
