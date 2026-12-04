
-- =============================================
-- LalaSpin Database Setup
-- Database: RegistrationDB
-- =============================================

-- Create Database
IF DB_ID('RegistrationDB') IS NULL
BEGIN
    CREATE DATABASE RegistrationDB;
END
GO

USE RegistrationDB;
GO

-- =============================================
-- Users Table
-- =============================================

CREATE TABLE dbo.Users
(
    Id        INT IDENTITY(1,1) PRIMARY KEY,
    FirstName NVARCHAR(50) NOT NULL,
    LastName  NVARCHAR(50) NOT NULL,
    Age       INT NOT NULL,
    ContactNo NVARCHAR(20) NOT NULL,
    Username  NVARCHAR(50) NOT NULL UNIQUE,
    [Password] NVARCHAR(50) NOT NULL,
    Balance   DECIMAL(18,2) NOT NULL DEFAULT 0,
    IsAdmin   BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME NOT NULL DEFAULT GETDATE()
);
GO

-- =============================================
-- WinHistory Table
-- =============================================

CREATE TABLE dbo.WinHistory
(
    Id         INT IDENTITY(1,1) PRIMARY KEY,
    UserId     INT NOT NULL,
    Bet        DECIMAL(18,2) NOT NULL,
    WinAmount  DECIMAL(18,2) NOT NULL,
    IsFreeSpin BIT NOT NULL DEFAULT 0,
    IsBonus    BIT NOT NULL DEFAULT 0,
    WonAt      DATETIME NOT NULL DEFAULT GETDATE(),

    CONSTRAINT FK_WinHistory_Users
        FOREIGN KEY (UserId) REFERENCES dbo.Users(Id)
);
GO

-- =============================================
-- Default Admin Account
-- =============================================

INSERT INTO dbo.Users
    (FirstName, LastName, Age, ContactNo, Username, [Password], Balance, IsAdmin)
VALUES
    ('Admin', 'Admin', 18, '0000000000', 'admin', 'admin123', 0, 1);
GO

-- =============================================
-- View Database Records
-- =============================================

SELECT * FROM dbo.Users;
SELECT * FROM dbo.WinHistory;
GO
