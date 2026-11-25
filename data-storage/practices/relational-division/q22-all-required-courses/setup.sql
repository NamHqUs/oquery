-- Q22 setup: Students enrolled in ALL required courses
IF DB_ID(N'Practice') IS NULL EXEC(N'CREATE DATABASE Practice');
GO
USE Practice;
GO
DROP TABLE IF EXISTS dbo.Enrollments;
DROP TABLE IF EXISTS dbo.Courses;
GO
CREATE TABLE dbo.Courses (
    CourseId   int          NOT NULL PRIMARY KEY,
    CourseName nvarchar(50) NOT NULL,
    IsRequired bit          NOT NULL
);
CREATE TABLE dbo.Enrollments (
    EnrollmentId int         NOT NULL PRIMARY KEY,
    StudentId    int         NOT NULL,
    CourseId     int         NOT NULL,
    Status       varchar(20) NOT NULL  -- 'Enrolled' or 'Dropped'
);
INSERT INTO dbo.Courses (CourseId, CourseName, IsRequired) VALUES
(101, N'Mathematics', 1), (102, N'English', 1), (103, N'Biology', 1),
(201, N'Art', 0);
INSERT INTO dbo.Enrollments (EnrollmentId, StudentId, CourseId, Status) VALUES
(1, 1, 101, 'Enrolled'), (2, 1, 102, 'Enrolled'), (3, 1, 103, 'Enrolled'), (4, 1, 201, 'Enrolled'),
(5, 2, 101, 'Enrolled'), (6, 2, 102, 'Enrolled'), (7, 2, 103, 'Dropped'),
(8, 3, 101, 'Enrolled'), (9, 3, 102, 'Enrolled'), (10, 3, 102, 'Enrolled'), (11, 3, 103, 'Enrolled');
GO
