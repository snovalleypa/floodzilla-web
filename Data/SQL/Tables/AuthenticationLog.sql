SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [AuthenticationLog]
(
	[Id] [int] IDENTITY(1,1) NOT NULL,
    [Action] [nvarchar](256) NOT NULL,
    [Timestamp] [datetime] NOT NULL,
    [RemoteAddress] [varchar](100) NULL,
    [UserName] [nvarchar](256) NULL,
	[AspNetUserId] [nvarchar](450) NULL,
    [Result] [varchar](100) NOT NULL,
	[Exception] [nvarchar](200) NULL
) ON [PRIMARY]

GO
