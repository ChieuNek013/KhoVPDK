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
    public enum LocNhanhHoSo
    {
        None = 0,
        NoThuaDat = 1,
        NoStorage = 2,
        NoDvhcMoi = 3,
        NoVanBan = 4
    }

    public sealed class ThongKeLocNhanhHoSo
    {
        public int NoThuaDat { get; set; }
        public int NoStorage { get; set; }
        public int NoDvhcMoi { get; set; }
        public int NoVanBan { get; set; }
    }

    public class TraCuuHoSoBoLoc
    {
        public string MaHoSo { get; set; } = string.Empty;
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string TinhTrang { get; set; } = string.Empty;
        public List<string>? DvhcCuIds { get; set; }
        public string? DvhcMoiId { get; set; }
        public string NhomHoSo { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public DateTime? NgayBanHanh { get; set; }
        public DateTime? TuNam { get; set; }
        public DateTime? DenNam { get; set; }
        public string To { get; set; } = string.Empty;
        public string Thua { get; set; } = string.Empty;
        public int? KhoId { get; set; }
        public int? KeId { get; set; }
        public int? NganId { get; set; }
        public int? HopId { get; set; }
        public string SoKyHieu { get; set; } = string.Empty;
        public string TacGia { get; set; } = string.Empty;
        public string TrichYeu { get; set; } = string.Empty;
        public string TuKhoa { get; set; } = string.Empty;
        public LocNhanhHoSo MucLocNhanh { get; set; } = LocNhanhHoSo.None;
        public List<int>? DanhSachId { get; set; }

        public TraCuuHoSoBoLoc WithIds(List<int>? ids)
        {
            var copy = (TraCuuHoSoBoLoc)MemberwiseClone();
            copy.DanhSachId = ids;
            return copy;
        }

        public bool HasChiTietFilter =>
            !string.IsNullOrEmpty(SoKyHieu) || !string.IsNullOrEmpty(TacGia) ||
            !string.IsNullOrEmpty(TrichYeu) || NgayBanHanh.HasValue ||
            TuNam.HasValue || DenNam.HasValue;

        public bool NeedsLoai => !string.IsNullOrEmpty(LoaiHoSo) || !string.IsNullOrEmpty(NhomHoSo);

        public bool NeedsStorage => KhoId.HasValue || KeId.HasValue || NganId.HasValue || HopId.HasValue;
    }

    public class HoSoTraCuuItem : INotifyPropertyChanged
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
        public int IdHoSo { get; set; }
        public string MaHoSo { get; set; } = string.Empty;
        public string SoHoSo { get; set; } = string.Empty;
        public string TenHoSo { get; set; } = string.Empty;
        public string NoiDungHoSo { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public string Thua { get; set; } = string.Empty;
        public string LoaiHoSo { get; set; } = string.Empty;
        public string NhomHoSo { get; set; } = string.Empty;
        public string DonViCu { get; set; } = string.Empty;
        public string DonViMoi { get; set; } = string.Empty;
        public string SoKyHieu { get; set; } = string.Empty;
        public string TacGia { get; set; } = string.Empty;
        public string TrichYeu { get; set; } = string.Empty;
        public DateTime? NgayVanBan { get; set; }
        public string TinhTrang { get; set; } = string.Empty;
        public string Kho { get; set; } = string.Empty;
        public string Ke { get; set; } = string.Empty;
        public string Ngan { get; set; } = string.Empty;
        public string Hop { get; set; } = string.Empty;

        public string NgayVanBanText => NgayVanBan.HasValue ? NgayVanBan.Value.ToString("dd/MM/yyyy") : string.Empty;
    }

    public sealed class TraCuuHoSoService : DichVuCoSo
    {
        private static class TenSp
        {
            public const string DemLocNhanh = "sp_HoSo_DemLocNhanh";
            public const string DemTimKiem = "sp_HoSo_DemTimKiem";
            public const string TimKiem = "sp_HoSo_TimKiem";
        }

        private static readonly TimeSpan CacheLocNhanhTtl = TimeSpan.FromSeconds(60);
        private static readonly object _cacheLock = new object();
        private static ThongKeLocNhanhHoSo? _cacheLocNhanh;
        private static string _cacheLocNhanhKhoa = string.Empty;
        private static DateTime _cacheLocNhanhUtc = DateTime.MinValue;

        public static void XoaCacheLocNhanh()
        {
            lock (_cacheLock)
            {
                _cacheLocNhanh = null;
                _cacheLocNhanhKhoa = string.Empty;
                _cacheLocNhanhUtc = DateTime.MinValue;
            }
        }

        public async Task<ThongKeLocNhanhHoSo?> LaySoLuongLocNhanhAsync(bool boQuaCache = false, CancellationToken ct = default)
        {
            string khoaDonVi = PhamViDonVi.TaoKhoaCache();
            if (!boQuaCache)
            {
                lock (_cacheLock)
                {
                    if (_cacheLocNhanh != null
                        && string.Equals(_cacheLocNhanhKhoa, khoaDonVi, StringComparison.OrdinalIgnoreCase)
                        && (DateTime.UtcNow - _cacheLocNhanhUtc) < CacheLocNhanhTtl)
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
                {
                    await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, TenSp.DemLocNhanh, ct: ct).ConfigureAwait(false);
                    using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
                            return null;

                        var kq = new ThongKeLocNhanhHoSo
                        {
                            NoThuaDat = reader.GetInt32(0),
                            NoStorage = reader.GetInt32(1),
                            NoDvhcMoi = reader.GetInt32(2),
                            NoVanBan = reader.GetInt32(3)
                        };

                        lock (_cacheLock)
                        {
                            _cacheLocNhanh = kq;
                            _cacheLocNhanhKhoa = khoaDonVi;
                            _cacheLocNhanhUtc = DateTime.UtcNow;
                        }
                        return kq;
                    }
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }

        public async Task<int> DemTongAsync(TraCuuHoSoBoLoc filter, CancellationToken ct = default)
        {
            try
            {
                using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
                using (var cmd = new SqlCommand(TenSp.DemTimKiem, conn)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 120
                })
                {
                    GanThamSoLoc(cmd, filter);
                    await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, TenSp.DemTimKiem, ct: ct).ConfigureAwait(false);
                    object? result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    return (result == null || result == DBNull.Value) ? 0 : Convert.ToInt32(result);
                }
            }
            catch (Exception ex) when (LaLoiHuy(ex, ct))
            {
                throw new OperationCanceledException("Truy vấn đã bị hủy.", ex, ct);
            }
        }

        public async Task<List<HoSoTraCuuItem>> LayKetQuaAsync(
            TraCuuHoSoBoLoc filter,
            int pageNumber,
            int pageSize,
            CancellationToken ct = default)
        {
            var result = new List<HoSoTraCuuItem>();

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
                    await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, TenSp.TimKiem, ct: ct).ConfigureAwait(false);
                    cmd.Parameters.Add("@PageNumber", SqlDbType.Int).Value = pageNumber;
                    cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;
                    cmd.Parameters.Add("@UseKeyset", SqlDbType.Bit).Value = false;
                    cmd.Parameters.Add("@LastId", SqlDbType.BigInt).Value = DBNull.Value;

                    using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        int stt = ((pageNumber - 1) * pageSize) + 1;
                        while (await reader.ReadAsync(ct).ConfigureAwait(false))
                        {
                            result.Add(DocHoSo(reader, stt++));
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
            TraCuuHoSoBoLoc filter,
            int kichThuocLo,
            Action<HoSoTraCuuItem> xuLyDong,
            CancellationToken ct = default)
        {
            if (kichThuocLo <= 0) kichThuocLo = 2000;

            int tongDaXuat = 0;
            long? lastId = null;

            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            {
                while (true)
                {
                    ct.ThrowIfCancellationRequested();

                    int soDongLo = 0;
                    long minIdTrongLo = long.MaxValue;

                    using (var cmd = new SqlCommand(TenSp.TimKiem, conn)
                    {
                        CommandType = CommandType.StoredProcedure,
                        CommandTimeout = 120
                    })
                    {
                        GanThamSoLoc(cmd, filter);
                        await PhamViDonVi.GanThamSoDonViAnToanAsync(cmd, TenSp.TimKiem, ct: ct).ConfigureAwait(false);
                        cmd.Parameters.Add("@PageNumber", SqlDbType.Int).Value = 1;
                        cmd.Parameters.Add("@PageSize", SqlDbType.Int).Value = kichThuocLo;
                        cmd.Parameters.Add("@UseKeyset", SqlDbType.Bit).Value = true;
                        cmd.Parameters.Add("@LastId", SqlDbType.BigInt).Value = lastId.HasValue ? (object)lastId.Value : DBNull.Value;

                        using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                        {
                            while (await reader.ReadAsync(ct).ConfigureAwait(false))
                            {
                                long idHoSo = reader.IsDBNull(0) ? 0L : Convert.ToInt64(reader.GetValue(0));
                                if (idHoSo < minIdTrongLo) minIdTrongLo = idHoSo;

                                tongDaXuat++;
                                soDongLo++;
                                xuLyDong(DocHoSo(reader, tongDaXuat));
                            }
                        }
                    }

                    if (soDongLo < kichThuocLo) break;
                    lastId = minIdTrongLo;
                }
            }

            return tongDaXuat;
        }

        private static void GanThamSoLoc(SqlCommand cmd, TraCuuHoSoBoLoc filter)
        {
            cmd.Parameters.Add("@MucLocNhanh", SqlDbType.Int).Value = (int)filter.MucLocNhanh;
            cmd.Parameters.Add("@DanhSachId", SqlDbType.NVarChar, -1).Value =
                filter.DanhSachId != null && filter.DanhSachId.Count > 0
                    ? (object)string.Join(",", filter.DanhSachId)
                    : DBNull.Value;

            cmd.Parameters.Add("@SoKyHieu", SqlDbType.NVarChar, 100).Value = ChuHoacDbNull(filter.SoKyHieu);
            cmd.Parameters.Add("@TacGia", SqlDbType.NVarChar, 250).Value = ChuHoacDbNull(filter.TacGia);
            cmd.Parameters.Add("@TrichYeu", SqlDbType.NVarChar, 500).Value = ChuHoacDbNull(filter.TrichYeu);
            cmd.Parameters.Add("@NgayBanHanh", SqlDbType.Date).Value = filter.NgayBanHanh.HasValue ? (object)filter.NgayBanHanh.Value.Date : DBNull.Value;
            cmd.Parameters.Add("@TuNgay", SqlDbType.Date).Value = filter.TuNam.HasValue ? (object)new DateTime(filter.TuNam.Value.Year, 1, 1) : DBNull.Value;
            cmd.Parameters.Add("@DenNgay", SqlDbType.Date).Value = filter.DenNam.HasValue && filter.DenNam.Value.Year < 9999
                    ? (object)new DateTime(filter.DenNam.Value.Year + 1, 1, 1) : DBNull.Value;

            cmd.Parameters.Add("@To", SqlDbType.VarChar, 10).Value = ChuHoacDbNull(filter.To);
            cmd.Parameters.Add("@Thua", SqlDbType.VarChar, 10).Value = ChuHoacDbNull(filter.Thua);
            cmd.Parameters.Add("@TuKhoa", SqlDbType.NVarChar, 250).Value = ChuHoacDbNull(filter.TuKhoa);
            cmd.Parameters.Add("@MaHoSo", SqlDbType.NVarChar, 100).Value = ChuHoacDbNull(filter.MaHoSo);
            cmd.Parameters.Add("@SoHoSo", SqlDbType.NVarChar, 50).Value = ChuHoacDbNull(filter.SoHoSo);
            cmd.Parameters.Add("@TenHoSo", SqlDbType.NVarChar, 250).Value = ChuHoacDbNull(filter.TenHoSo);
            cmd.Parameters.Add("@TinhTrang", SqlDbType.NVarChar, 100).Value = ChuHoacDbNull(filter.TinhTrang);

            bool dvhcCuRong = filter.DvhcCuIds != null && filter.DvhcCuIds.Count == 0;
            cmd.Parameters.Add("@DvhcCuRong", SqlDbType.Bit).Value = dvhcCuRong;
            cmd.Parameters.Add("@DvhcCuIds", SqlDbType.NVarChar, -1).Value = filter.DvhcCuIds != null && filter.DvhcCuIds.Count > 0
                    ? (object)string.Join(",", filter.DvhcCuIds) : DBNull.Value;
            cmd.Parameters.Add("@DvhcMoiId", SqlDbType.VarChar, 5).Value = ChuHoacDbNull(filter.DvhcMoiId);

            cmd.Parameters.Add("@NhomHoSo", SqlDbType.NVarChar, 200).Value = ChuHoacDbNull(filter.NhomHoSo);
            cmd.Parameters.Add("@LoaiHoSo", SqlDbType.NVarChar, 200).Value = ChuHoacDbNull(filter.LoaiHoSo);
            cmd.Parameters.Add("@NoiDung", SqlDbType.NVarChar, 500).Value = ChuHoacDbNull(filter.NoiDung);

            cmd.Parameters.Add("@KhoId", SqlDbType.Int).Value = Db(filter.KhoId);
            cmd.Parameters.Add("@KeId", SqlDbType.Int).Value = Db(filter.KeId);
            cmd.Parameters.Add("@NganId", SqlDbType.Int).Value = Db(filter.NganId);
            cmd.Parameters.Add("@HopId", SqlDbType.Int).Value = Db(filter.HopId);
        }

        private static object ChuHoacDbNull(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return DBNull.Value;
            return s.Trim();
        }

        private static HoSoTraCuuItem DocHoSo(SqlDataReader reader, int stt)
        {
            return new HoSoTraCuuItem
            {
                Stt = stt,
                IdHoSo = reader.Int("ID_HoSo") ?? 0,
                MaHoSo = reader.Str("MaHoSo"),
                SoHoSo = reader.Str("SoHoSo"),
                TenHoSo = reader.Str("TenHoSo"),
                NoiDungHoSo = reader.Str("NoiDungHoSo"),
                To = reader.Str("DsTo"),
                Thua = reader.Str("DsThua"),
                LoaiHoSo = reader.Str("LoaiHoSo"),
                NhomHoSo = reader.Str("NhomHoSo"),
                DonViCu = NhapLieu.ChuanHoaMotDong(reader.Str("DonViCu")),
                DonViMoi = NhapLieu.ChuanHoaMotDong(reader.Str("DonViMoi")),
                SoKyHieu = reader.Str("SoKyHieu"),
                TacGia = reader.Str("TacGia"),
                TrichYeu = reader.Str("TrichYeu"),
                NgayVanBan = reader.Date("NgayVanBan"),
                TinhTrang = reader.Str("TinhTrang"),
                Kho = reader.Str("Kho"),
                Ke = reader.Str("Ke"),
                Ngan = reader.Str("Ngan"),
                Hop = reader.Str("Hop")
            };
        }

        public static string NhanLocNhanh(LocNhanhHoSo mode)
        {
            switch (mode)
            {
                case LocNhanhHoSo.NoThuaDat: return "Chưa có tờ thửa";
                case LocNhanhHoSo.NoStorage: return "Chưa có vị trí lưu trữ";
                case LocNhanhHoSo.NoDvhcMoi: return "Chưa có xã/phường mới";
                case LocNhanhHoSo.NoVanBan: return "Chưa có văn bản chi tiết";
                default: return string.Empty;
            }
        }
    }
}
