using Microsoft.Data.SqlClient;

namespace FzCommon
{
    public class AuthenticationLog(DateTime timestamp, string action, string result, int id = -1)
    {
        public int Id { get; } = id;
        public string Action { get; } = action;
        public string Result { get; } = result;
        public DateTime Timestamp { get; } = timestamp;
        public string? RemoteAddress { get; set; }
        public string? Username { get; set; }
        public string? AspNetUserId { get; set; }
        public string? Exception { get; set; }

        public static async Task LogAuthenticationEvent(SqlConnection sqlcn, string action, string result, string? remoteAddress, string? username = null, string? aspNetUserId = null, string? exception = null)
        {
            try
            {
                AuthenticationLog log = new(DateTime.UtcNow, action, result)
                {
                    RemoteAddress = remoteAddress,
                    Username = username,
                    AspNetUserId = aspNetUserId,
                    Exception = exception
                };
                await log.SaveAsync(sqlcn);
            }
            catch (Exception e)
            {
                ErrorManager.ReportException(ErrorSeverity.Major, "LogAuthenticationEvent", e);
            }
        }

        public static async Task LogAuthenticationEvent(string action, string result, string? remoteAddress, string? username = null, string? aspNetUserId = null, string? exception = null)
        {
            try
            {
                using SqlConnection sqlcn = new(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                await sqlcn.OpenAsync();
                await LogAuthenticationEvent(sqlcn, action, result, remoteAddress, username, aspNetUserId, exception);
            }
            catch (Exception e)
            {
                ErrorManager.ReportException(ErrorSeverity.Major, "LogAuthenticationEvent", e);
            }
        }

        public static AuthenticationLog InstantiateFromReader(SqlDataReader rdr)
        {
            int id = SqlHelper.Read<int>(rdr, "Id");
            string action = SqlHelper.Read<string>(rdr, "Action");
            string result = SqlHelper.Read<string>(rdr, "Result");
            DateTime timestamp = SqlHelper.Read<DateTime>(rdr, "Timestamp");
            string? remoteAddress = SqlHelper.Read<string?>(rdr, "RemoteAddress");
            string? username = SqlHelper.Read<string?>(rdr, "Username");
            string? aspNetUserId = SqlHelper.Read<string?>(rdr, "AspNetUserId");
            string? exception = SqlHelper.Read<string?>(rdr, "Exception");
            AuthenticationLog ret = new(timestamp, action, result, id)
            {
                RemoteAddress = remoteAddress,
                Username = username,
                AspNetUserId = aspNetUserId,
                Exception = exception
            };
            return ret;
        }

        public async Task SaveAsync(SqlConnection sqlcn)
        {
            if (this.Id != -1)
            {
                throw new ApplicationException("AuthenticationLog entries cannot be resaved!");
            }
            using SqlCommand cmd = new SqlCommand("SaveAuthenticationLog", sqlcn);
            cmd.CommandType = System.Data.CommandType.StoredProcedure;
            cmd.Parameters.AddWithValue("@Action", this.Action);
            cmd.Parameters.AddWithValue("@Timestamp", this.Timestamp);
            cmd.Parameters.AddWithValue("@Result", this.Result);
            if (this.RemoteAddress != null)
            {
                cmd.Parameters.AddWithValue("@RemoteAddress", this.RemoteAddress);
            }
            if (this.Username != null)
            {
                cmd.Parameters.AddWithValue("@Username", this.Username);
            }
            if (this.AspNetUserId != null)
            {
                cmd.Parameters.AddWithValue("@AspNetUserId", this.AspNetUserId);
            }
            if (this.Exception != null)
            {
                cmd.Parameters.AddWithValue("@Exception", this.Exception);
            }
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
