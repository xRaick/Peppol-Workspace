CREATE TABLE dbo.InboxNotifications (
 Id uniqueidentifier NOT NULL PRIMARY KEY,
 DocumentId uniqueidentifier NOT NULL,
 Environment int NOT NULL,
 Mailbox nvarchar(320) NOT NULL,
 State nvarchar(32) NOT NULL,
 AudienceGroup nvarchar(max) NOT NULL,
 MessageId nvarchar(max) NOT NULL,
 Subject nvarchar(max) NOT NULL,
 Body nvarchar(max) NOT NULL,
 Sender nvarchar(max) NOT NULL,
 Host nvarchar(max) NOT NULL,
 Port int NOT NULL,
 Response nvarchar(max) NOT NULL,
 Error nvarchar(max) NOT NULL,
 ArtifactId uniqueidentifier NULL,
 CreatedUtc datetimeoffset NOT NULL,
 StartedUtc datetimeoffset NULL,
 CompletedUtc datetimeoffset NULL,
 CONSTRAINT FK_InboxNotifications_Documents FOREIGN KEY (DocumentId) REFERENCES dbo.Documents(Id)
);
CREATE UNIQUE INDEX IX_InboxNotifications_Environment_DocumentId_Mailbox ON dbo.InboxNotifications(Environment,DocumentId,Mailbox);
