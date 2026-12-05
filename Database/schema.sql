-- MySQL 8.4 / InnoDB. Applied on startup; existing tables and data are preserved.

CREATE TABLE IF NOT EXISTS `Organizations` (
    `Id` int NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `Name` varchar(120) NOT NULL,
    `MaxReservationMinutes` int NOT NULL DEFAULT 10080,
    `CreatedAt` datetime(6) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `Users` (
    `Id` int NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `FirstName` varchar(80) NOT NULL,
    `LastName` varchar(80) NOT NULL,
    `Email` varchar(254) NOT NULL,
    `PasswordHash` varchar(512) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    UNIQUE INDEX `IX_Users_Email` (`Email`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `Managers` (
    `Id` int NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `OrganizationId` int NOT NULL,
    `FirstName` varchar(80) NOT NULL,
    `LastName` varchar(80) NOT NULL,
    `Email` varchar(254) NOT NULL,
    `PasswordHash` varchar(512) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `AK_Managers_Id_OrganizationId` UNIQUE (`Id`, `OrganizationId`),
    CONSTRAINT `FK_Managers_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`Id`) ON DELETE RESTRICT,
    UNIQUE INDEX `IX_Managers_Email` (`Email`),
    INDEX `IX_Managers_OrganizationId` (`OrganizationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `ParkingLots` (
    `Id` int NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `OrganizationId` int NOT NULL,
    `Name` varchar(120) NOT NULL,
    `Address` varchar(240) NOT NULL,
    `LayoutVersion` int NOT NULL DEFAULT 0,
    `LayoutArrows` json NULL,
    `MaxReservationMinutes` int NULL,
    `CreatedAt` datetime(6) NOT NULL,
    CONSTRAINT `AK_ParkingLots_Id_OrganizationId` UNIQUE (`Id`, `OrganizationId`),
    CONSTRAINT `FK_ParkingLots_Organizations_OrganizationId` FOREIGN KEY (`OrganizationId`) REFERENCES `Organizations` (`Id`) ON DELETE RESTRICT,
    INDEX `IX_ParkingLots_OrganizationId` (`OrganizationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `ParkingSpots` (
    `Id` int NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `OrganizationId` int NOT NULL,
    `ParkingLotId` int NOT NULL,
    `Number` varchar(20) NOT NULL,
    `IsReservable` int NOT NULL,
    `IsDeleted` int NOT NULL DEFAULT 0,
    `X` double NULL,
    `Y` double NULL,
    `Rotation` int NOT NULL DEFAULT 0,
    CONSTRAINT `AK_ParkingSpots_Id_OrganizationId` UNIQUE (`Id`, `OrganizationId`),
    CONSTRAINT `FK_ParkingSpots_ParkingLots_ParkingLotId_OrganizationId` FOREIGN KEY (`ParkingLotId`, `OrganizationId`) REFERENCES `ParkingLots` (`Id`, `OrganizationId`) ON DELETE RESTRICT,
    UNIQUE INDEX `IX_ParkingSpots_ParkingLotId_Number` (`ParkingLotId`, `Number`),
    INDEX `IX_ParkingSpots_ParkingLotId_OrganizationId` (`ParkingLotId`, `OrganizationId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;

CREATE TABLE IF NOT EXISTS `Reservations` (
    `Id` bigint NOT NULL AUTO_INCREMENT PRIMARY KEY,
    `ReservationId` char(36) NOT NULL,
    `OrganizationId` int NOT NULL,
    `ParkingSpotId` int NOT NULL,
    `UserId` int NOT NULL,
    `StartTime` datetime(6) NOT NULL,
    `EndTime` datetime(6) NOT NULL,
    `Status` varchar(16) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `CancelledByUserId` int NULL,
    `CancelledByManagerId` int NULL,
    CONSTRAINT `FK_Reservations_Managers_CancelledByManagerId_OrganizationId` FOREIGN KEY (`CancelledByManagerId`, `OrganizationId`) REFERENCES `Managers` (`Id`, `OrganizationId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Reservations_ParkingSpots_ParkingSpotId_OrganizationId` FOREIGN KEY (`ParkingSpotId`, `OrganizationId`) REFERENCES `ParkingSpots` (`Id`, `OrganizationId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Reservations_Users_CancelledByUserId` FOREIGN KEY (`CancelledByUserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Reservations_Users_UserId` FOREIGN KEY (`UserId`) REFERENCES `Users` (`Id`) ON DELETE RESTRICT,
    INDEX `IX_Reservations_CancelledByManagerId_OrganizationId` (`CancelledByManagerId`, `OrganizationId`),
    INDEX `IX_Reservations_CancelledByUserId` (`CancelledByUserId`),
    INDEX `IX_Reservations_OrganizationId_Status` (`OrganizationId`, `Status`),
    INDEX `IX_Reservations_ParkingSpotId_OrganizationId` (`ParkingSpotId`, `OrganizationId`),
    INDEX `IX_Reservations_ParkingSpotId_Status_StartTime_EndTime` (`ParkingSpotId`, `Status`, `StartTime`, `EndTime`),
    UNIQUE INDEX `IX_Reservations_ReservationId_Status` (`ReservationId`, `Status`),
    INDEX `IX_Reservations_UserId_Status` (`UserId`, `Status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
