-- Creates the Practice database (SQL Server). Safe to run more than once.
IF DB_ID(N'Practice') IS NULL
    CREATE DATABASE Practice;
GO
