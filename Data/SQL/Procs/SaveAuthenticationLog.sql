SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [SaveAuthenticationLog]
    @Action nvarchar(256),
    @Timestamp datetime,
    @Result varchar(100),
    @RemoteAddress varchar(100) = null,
    @UserName nvarchar(256) = null,
    @AspNetUserId nvarchar(450) = null,
    @Exception nvarchar(200) = null

AS
BEGIN
  INSERT INTO AuthenticationLog (Action, Timestamp, Result, RemoteAddress, UserName, AspNetUserId, Exception)
    VALUES (@Action, @Timestamp, @Result, @RemoteAddress, @UserName, @AspNetUserId, @Exception)
  END
GO
