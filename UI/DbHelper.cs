#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    internal static class DbConnectionProvider
    {
        private const string _connectionString = @"Data Source=192.167.3.4;Initial Catalog=TestQLV2;User ID=sa;Password=123456789;Encrypt=False;";

        public static string ConnectionString => _connectionString;

        public static SqlConnection GetConnection()
            => new SqlConnection(_connectionString);
    }

    public sealed class LookupItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public override string ToString() => Name;
    }

    internal static class Db
    {
        public static string ConnectionString => DbConnectionProvider.ConnectionString;

        public static SqlParameter P(string name, object? value)
            => new SqlParameter(name, value ?? DBNull.Value);

        public static Task<List<LookupItem>> GetLookupAsync(string sql, params SqlParameter[] ps)
            => GetLookupAsync(sql, CancellationToken.None, ps);

        public static async Task<List<LookupItem>> GetLookupAsync(string sql, CancellationToken ct, params SqlParameter[] ps)
        {
            var result = new List<LookupItem>();
            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using (var cmd = new SqlCommand(sql, conn))
                {
                    if (sql.StartsWith("sp_", StringComparison.OrdinalIgnoreCase))
                        cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    if (ps.Length > 0) cmd.Parameters.AddRange(ps);
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            string name = rd.IsDBNull(1) ? string.Empty : Convert.ToString(rd.GetValue(1))!.Trim();
                            if (name.Length == 0) continue;
                            result.Add(new LookupItem { Id = Convert.ToInt32(rd.GetValue(0)), Name = name });
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<List<LookupItem>> GetLookupTheoDonViAsync(string tenSp, CancellationToken ct = default)
        {
            var result = new List<LookupItem>();
            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using (var cmd = new SqlCommand(tenSp, conn)
                {
                    CommandType = System.Data.CommandType.StoredProcedure
                })
                {
                    await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, tenSp, ct: ct).ConfigureAwait(false);
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            string name = rd.IsDBNull(1) ? string.Empty : Convert.ToString(rd.GetValue(1))!.Trim();
                            if (name.Length == 0) continue;
                            result.Add(new LookupItem { Id = Convert.ToInt32(rd.GetValue(0)), Name = name });
                        }
                    }
                }
            }
            return result;
        }

        public static Task<List<string>> GetNamesAsync(string sql, params SqlParameter[] ps)
            => GetNamesAsync(sql, CancellationToken.None, ps);

        public static async Task<List<string>> GetNamesAsync(string sql, CancellationToken ct, params SqlParameter[] ps)
        {
            var result = new List<string>();
            using (var conn = DbConnectionProvider.GetConnection())
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using (var cmd = new SqlCommand(sql, conn))
                {
                    if (sql.StartsWith("sp_", StringComparison.OrdinalIgnoreCase))
                        cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    if (ps.Length > 0) cmd.Parameters.AddRange(ps);
                    using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            if (rd.IsDBNull(0)) continue;
                            string name = Convert.ToString(rd.GetValue(0))!.Trim();
                            if (name.Length > 0) result.Add(name);
                        }
                    }
                }
            }
            return result;
        }

        public static string Str(this SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? string.Empty : Convert.ToString(r.GetValue(i))?.Trim() ?? string.Empty;
        }

        public static int? Int(this SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? (int?)null : Convert.ToInt32(r.GetValue(i));
        }

        public static DateTime? Date(this SqlDataReader r, string col)
        {
            int i = r.GetOrdinal(col);
            return r.IsDBNull(i) ? (DateTime?)null : Convert.ToDateTime(r.GetValue(i));
        }
    }
}