#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    public enum LocNhanhBanDo
    {
        None = 0,
        NoToBanDo = 1,
        NoStorage = 2,
        NoDvhcMoi = 3
    }

    public sealed class ThongKeLocNhanhBanDo
    {
        public int NoToBanDo { get; set; }
        public int NoStorage { get; set; }
        public int NoDvhcMoi { get; set; }
    }

    public class TraCuuBanDoBoLoc
    {
        public string TapBD { get; set; } = string.Empty;
        public string ToBD { get; set; } = string.Empty;
        public string TyLe { get; set; } = string.Empty;
        public List<string>? DvhcCuIds { get; set; }
        public string? DvhcMoiId { get; set; }
        public string PhuongXaMoi { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NhomBanDo { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public DateTime? NgayDoVe { get; set; }
        public DateTime? NgayPheDuyet { get; set; }
        public int? KhoId { get; set; }
        public int? KeId { get; set; }
        public int? NganId { get; set; }
        public string TuKhoa { get; set; } = string.Empty;
        public LocNhanhBanDo MucLocNhanh { get; set; } = LocNhanhBanDo.None;
        public List<int>? DanhSachId { get; set; }

        public TraCuuBanDoBoLoc WithIds(List<int>? ids)
        {
            var copy = (TraCuuBanDoBoLoc)MemberwiseClone();
            copy.DanhSachId = ids;
            return copy;
        }
    }

    public class HoSoBanDoTraCuuItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _isSelected;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public int Stt { get; set; }
        public int IdHoSoBD { get; set; }
        public string TapBDSo { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NhomHoSo { get; set; } = string.Empty;
        public string DonViCu { get; set; } = string.Empty;
        public string DonViMoi { get; set; } = string.Empty;
        public string TongSoToBD { get; set; } = string.Empty;
        public string NgayDoVe { get; set; } = string.Empty;
        public string NgayPheDuyet { get; set; } = string.Empty;
        public string DiaSo { get; set; } = string.Empty;
        public string Kho { get; set; } = string.Empty;
        public string Ke { get; set; } = string.Empty;
        public string Ngan { get; set; } = string.Empty;
        public string GhiChu { get; set; } = string.Empty;
        public string Xem { get; set; } = "Xem";
    }

    public sealed class TraCuuBanDoService : DichVuCoSo
    {
        private static class TenSp
        {
            public const string DemLocNhanh = "sp_TraCuuBanDo_DemLocNhanh";
            public const string DemTimKiem = "sp_TraCuuBanDo_DemTimKiem";
            public const string TimKiem = "sp_TraCuuBanDo_TimKiem";
        }

        private static readonly TimeSpan CacheLocNhanhTtl = TimeSpan.FromSeconds(60);
        private static readonly object _cacheLock = new object();
        private static ThongKeLocNhanhBanDo? _cacheLocNhanh;
        private static DateTime _cacheLocNhanhUtc = DateTime.MinValue;

        public static void XoaCacheLocNhanh()
        {
            lock (_cacheLock)
            {
                _cacheLocNhanh = null;
                _cacheLocNhanhUtc = DateTime.MinValue;
            }
        }

        public async Task<ThongKeLocNhanhBanDo?> LaySoLuongLocNhanhAsync(bool boQuaCache = false, CancellationToken ct = default)
        {
            if (!boQuaCache)
            {
                lock (_cacheLock)
                {
                    if (_cacheLocNhanh != null && (DateTime.UtcNow - _cacheLocNhanhUtc) < CacheLocNhanhTtl)
                        return _cacheLocNhanh;
                }
            }

            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(TenSp.DemLocNhanh, conn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 120
                })
                using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                        return null;

                    var kq = new ThongKeLocNhanhBanDo
                    {
                        NoToBanDo = reader.GetInt32(0),
                        NoStorage = reader.GetInt32(1),
                        NoDvhcMoi = reader.GetInt32(2)
                    };

                    lock (_cacheLock)
                    {
                        _cacheLocNhanh = kq;
                        _cacheLocNhanhUtc = DateTime.UtcNow;
                    }
                    return kq;
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }

        public async Task<int> DemTongAsync(TraCuuBanDoBoLoc filter, CancellationToken ct = default)
        {
            object? result = await LayGiaTriAsync(
                TenSp.DemTimKiem,
                cmd => GanThamSoLoc(cmd, filter),
                timeout: 120,
                ct: ct).ConfigureAwait(false);

            return (result == null || result == DBNull.Value) ? 0 : Convert.ToInt32(result);
        }

        public async Task<List<HoSoBanDoTraCuuItem>> LayKetQuaAsync(
            TraCuuBanDoBoLoc filter,
            int pageNumber,
            int pageSize,
            CancellationToken ct = default)
        {
            var result = new List<HoSoBanDoTraCuuItem>();

            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(TenSp.TimKiem, conn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 120
                })
                {
                    GanThamSoLoc(cmd, filter);
                    cmd.Parameters.Add("@PageNumber", SqlDbType.Int).Value = pageNumber;
                    cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;
                    cmd.Parameters.Add("@UseKeyset", SqlDbType.Bit).Value = false;
                    cmd.Parameters.Add("@LastId", SqlDbType.Int).Value = DBNull.Value;

                    using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        int stt = ((pageNumber - 1) * pageSize) + 1;
                        while (await reader.ReadAsync(ct).ConfigureAwait(false))
                        {
                            result.Add(DocHoSoBanDo(reader, stt++));
                        }
                    }
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }

            return result;
        }

        public async Task<int> XuatTheoLoAsync(
            TraCuuBanDoBoLoc filter,
            int kichThuocLo,
            Action<HoSoBanDoTraCuuItem> xuLyDong,
            CancellationToken ct = default)
        {
            if (kichThuocLo <= 0) kichThuocLo = 2000;

            int tongDaXuat = 0;
            int? lastId = null;

            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                {
                    while (true)
                    {
                        ct.ThrowIfCancellationRequested();

                        int soDongLo = 0;
                        int minIdTrongLo = int.MaxValue;

                        using (var cmd = new SqlCommand(TenSp.TimKiem, conn)
                        {
                            CommandType = CommandType.StoredProcedure,
                            CommandTimeout = 120
                        })
                        {
                            GanThamSoLoc(cmd, filter);
                            cmd.Parameters.Add("@PageNumber", SqlDbType.Int).Value = 1;
                            cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = kichThuocLo;
                            cmd.Parameters.Add("@UseKeyset", SqlDbType.Bit).Value = true;
                            cmd.Parameters.Add("@LastId", SqlDbType.Int).Value = lastId.HasValue ? (object)lastId.Value : DBNull.Value;

                            using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                            {
                                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                                {
                                    tongDaXuat++;
                                    soDongLo++;
                                    HoSoBanDoTraCuuItem item = DocHoSoBanDo(reader, tongDaXuat);
                                    if (item.IdHoSoBD < minIdTrongLo) minIdTrongLo = item.IdHoSoBD;
                                    xuLyDong(item);
                                }
                            }
                        }

                        if (soDongLo < kichThuocLo) break;
                        lastId = minIdTrongLo;
                    }
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }

            return tongDaXuat;
        }

        private static void GanThamSoLoc(SqlCommand cmd, TraCuuBanDoBoLoc filter)
        {
            cmd.Parameters.Add("@MucLocNhanh", SqlDbType.Int).Value = (int)filter.MucLocNhanh;
            cmd.Parameters.Add("@DanhSachId", SqlDbType.NVarChar, -1).Value = filter.DanhSachId != null && filter.DanhSachId.Count > 0 ? (object)string.Join(",", filter.DanhSachId) : DBNull.Value;

            cmd.Parameters.Add("@TapBD", SqlDbType.NVarChar, 100).Value = ChuHoacDbNull(filter.TapBD);
            cmd.Parameters.Add("@ToBD", SqlDbType.NVarChar, 50).Value = ChuHoacDbNull(filter.ToBD);
            cmd.Parameters.Add("@TyLe", SqlDbType.NVarChar, 100).Value = ChuHoacDbNull(filter.TyLe);
            cmd.Parameters.Add("@TuKhoa", SqlDbType.NVarChar, 250).Value = ChuHoacDbNull(filter.TuKhoa);

            cmd.Parameters.Add("@KhoId", SqlDbType.Int).Value = Db(filter.KhoId);
            cmd.Parameters.Add("@KeId", SqlDbType.Int).Value = Db(filter.KeId);
            cmd.Parameters.Add("@NganId", SqlDbType.Int).Value = Db(filter.NganId);

            bool dvhcCuRong = filter.DvhcCuIds != null && filter.DvhcCuIds.Count == 0;
            cmd.Parameters.Add("@DvhcCuRong", SqlDbType.Bit).Value = dvhcCuRong;
            cmd.Parameters.Add("@DvhcCuIds", SqlDbType.NVarChar, -1).Value = filter.DvhcCuIds != null && filter.DvhcCuIds.Count > 0 ? (object)string.Join(",", filter.DvhcCuIds) : DBNull.Value;

            cmd.Parameters.Add("@DvhcMoiId", SqlDbType.VarChar, 5).Value = ChuHoacDbNull(filter.DvhcMoiId);
            cmd.Parameters.Add("@PhuongXaMoi", SqlDbType.NVarChar, 200).Value =
                string.IsNullOrWhiteSpace(filter.DvhcMoiId) ? ChuHoacDbNull(filter.PhuongXaMoi) : DBNull.Value;

            cmd.Parameters.Add("@NhomBanDo", SqlDbType.NVarChar, 200).Value = ChuHoacDbNull(filter.NhomBanDo);
            cmd.Parameters.Add("@LoaiHoSo", SqlDbType.NVarChar, 200).Value = ChuHoacDbNull(filter.LoaiHoSo);
            cmd.Parameters.Add("@NoiDung", SqlDbType.NVarChar, 500).Value = ChuHoacDbNull(filter.NoiDung);

            cmd.Parameters.Add("@NgayDoVe", SqlDbType.Date).Value = filter.NgayDoVe.HasValue ? (object)filter.NgayDoVe.Value.Date : DBNull.Value;
            cmd.Parameters.Add("@NgayPheDuyet", SqlDbType.Date).Value = filter.NgayPheDuyet.HasValue ? (object)filter.NgayPheDuyet.Value.Date : DBNull.Value;
        }

        private static object ChuHoacDbNull(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return DBNull.Value;
            return s.Trim();
        }

        private static HoSoBanDoTraCuuItem DocHoSoBanDo(SqlDataReader reader, int stt)
        {
            return new HoSoBanDoTraCuuItem
            {
                Stt = stt,
                IdHoSoBD = reader.Int("IDHOSOBANDO") ?? 0,
                TapBDSo = reader.Str("TapBDSO"),
                NoiDung = reader.Str("NoiDung"),
                LoaiHoSo = reader.Str("LoaiHoSo"),
                NhomHoSo = reader.Str("NhomHoSo"),
                DonViCu = NhapLieu.ChuanHoaMotDong(reader.Str("DonViCu")),
                DonViMoi = NhapLieu.ChuanHoaMotDong(reader.Str("DonViMoi")),
                TongSoToBD = reader.Str("TongToBanDo"),
                NgayDoVe = reader.Date("NgayDoVe")?.ToString("dd/MM/yyyy") ?? string.Empty,
                NgayPheDuyet = reader.Date("NgayPheDuyet")?.ToString("dd/MM/yyyy") ?? string.Empty,
                DiaSo = reader.Str("SoDia"),
                Kho = reader.Str("Kho"),
                Ke = reader.Str("Ke"),
                Ngan = reader.Str("Ngan"),
                GhiChu = reader.Str("GhiChu"),
                Xem = "Xem"
            };
        }
    }
}
