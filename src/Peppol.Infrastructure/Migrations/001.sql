CREATE TABLE Documents(Id uniqueidentifier NOT NULL PRIMARY KEY, Environment int NOT NULL, Direction nvarchar(16) NOT NULL, Number nvarchar(max) NOT NULL, Party nvarchar(max) NOT NULL, Kind nvarchar(max) NOT NULL, Amount decimal(20,4) NOT NULL, Currency nvarchar(max) NOT NULL, Sender nvarchar(max) NOT NULL, Recipient nvarchar(max) NOT NULL, BuyerReference nvarchar(max) NOT NULL, OrderReference nvarchar(max) NOT NULL, OriginalHash nvarchar(64) NOT NULL, DocumentType nvarchar(max) NOT NULL, Process nvarchar(max) NOT NULL, Validation nvarchar(max) NOT NULL, Preview nvarchar(max) NOT NULL, RequiresPeppol bit NOT NULL, State int NOT NULL, CreatedUtc datetimeoffset NOT NULL, Version rowversion NOT NULL);
CREATE UNIQUE INDEX IX_Documents_Environment_Direction_OriginalHash ON Documents(Environment,Direction,OriginalHash);
ALTER TABLE Documents ADD BusinessStatus nvarchar(max) NOT NULL CONSTRAINT DF_Documents_BusinessStatus DEFAULT '';
CREATE TABLE Artifacts(Id uniqueidentifier NOT NULL PRIMARY KEY,DocumentId uniqueidentifier NOT NULL REFERENCES Documents(Id),Name nvarchar(max) NOT NULL,Kind nvarchar(max) NOT NULL,[Key] nvarchar(max) NOT NULL,Sha256 nvarchar(max) NOT NULL,Length bigint NOT NULL);
CREATE TABLE Events(Id bigint IDENTITY PRIMARY KEY,DocumentId uniqueidentifier NULL,Environment int NOT NULL,TimestampUtc datetimeoffset NOT NULL,Actor nvarchar(max) NOT NULL,Action nvarchar(max) NOT NULL,Details nvarchar(max) NOT NULL);
CREATE TABLE Attempts(Id uniqueidentifier NOT NULL PRIMARY KEY,DocumentId uniqueidentifier NOT NULL,Environment int NOT NULL,Channel nvarchar(max) NOT NULL,OperationId nvarchar(200) NOT NULL,ProviderDocumentId nvarchar(max) NOT NULL,Status nvarchar(max) NOT NULL,ActiveKey nvarchar(80) NULL,Payload nvarchar(max) NULL,CreatedUtc datetimeoffset NOT NULL);
CREATE UNIQUE INDEX IX_Attempts_ActiveKey ON Attempts(ActiveKey) WHERE ActiveKey IS NOT NULL;
CREATE INDEX IX_Attempts_Environment_OperationId ON Attempts(Environment,OperationId);
CREATE TABLE Jobs(Id uniqueidentifier NOT NULL PRIMARY KEY,Environment int NOT NULL,Kind nvarchar(max) NOT NULL,ReferenceId uniqueidentifier NOT NULL,State nvarchar(20) NOT NULL,Failures int NOT NULL,AvailableUtc datetimeoffset NOT NULL,LeaseUtc datetimeoffset NULL,Error nvarchar(max) NOT NULL);
CREATE INDEX IX_Jobs_State_AvailableUtc ON Jobs(State,AvailableUtc);
CREATE TABLE Inbox(Id uniqueidentifier NOT NULL PRIMARY KEY,Environment int NOT NULL,Hash nvarchar(64) NOT NULL,Payload nvarchar(max) NOT NULL,RawKey nvarchar(max) NOT NULL,ContentType nvarchar(max) NOT NULL,DocumentId uniqueidentifier NULL,ReceivedUtc datetimeoffset NOT NULL);
CREATE UNIQUE INDEX IX_Inbox_Environment_Hash ON Inbox(Environment,Hash);
CREATE TABLE Settings([Key] nvarchar(150) NOT NULL PRIMARY KEY,Value nvarchar(max) NOT NULL);
GO
CREATE TRIGGER AuditAppendOnly ON Events INSTEAD OF UPDATE,DELETE AS BEGIN THROW 51000,'Audit history cannot be changed or deleted.',1; END;
