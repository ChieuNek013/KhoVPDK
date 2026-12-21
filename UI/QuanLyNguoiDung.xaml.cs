#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Data.SqlClient;

namespace UI
{
    public sealed class MaTenMuc
    {
        public string Ma { get; set; } = string.Empty;
        public string Ten { get; set; } = string.Empty;
        public override string ToString() => Ten;
    }

    public sealed class NguoiDungQuanLyItem
    {
        public int Stt { get; set; }
        public int IdUser { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string DienThoai { get; set; } = string.Empty;
        public string IdPhongBan { get; set; } = string.Empty;
        public string TenPhongBan { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public string ChucVu { get; set; } = string.Empty;
        public string IdDonVi { get; set; } = string.Empty;
        public string TenDonVi { get; set; } = string.Empty;
        public DateTime NgayTao { get; set; }
        public bool NgungSuDung { get; set; }
        public int? IdNhomQuyen { get; set; }
        public string TenNhomQuyen { get; set; } = string.Empty;
        public int? IdQuyenLinhVuc { get; set; }
        public string TenQuyenLinhVuc { get; set; } = string.Empty;
        public DateTime? LanDangNhapCuoi { get; set; }
        public int SoNgayKhongDangNhap { get; set; }

        public string LanDangNhapCuoiText => LanDangNhapCuoi.HasValue
            ? LanDangNhapCuoi.Value.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : "Chưa đăng nhập";

        public string SoNgayKhongDangNhapText => LanDangNhapCuoi.HasValue ? $"{SoNgayKhongDangNhap} ngày" : $"Chưa ĐN ({SoNgayKhongDangNhap} ngày)";

        public bool CanhBaoKhongDangNhap => SoNgayKhongDangNhap >= 30 || !LanDangNhapCuoi.HasValue;

        public string TrangThaiText => NgungSuDung ? "Ngừng sử dụng" : "Đang hoạt động";
    }

    public sealed class DanhMucNguoiDung
    {
        public List<MaTenMuc> DonVi { get; } = new List<MaTenMuc>();
        public List<MaTenMuc> PhongBan { get; } = new List<MaTenMuc>();
        public List<LookupItem> NhomQuyen { get; } = new List<LookupItem>();
        public List<LookupItem> QuyenLinhVuc { get; } = new List<LookupItem>();
    }

    public sealed class KetQuaPhanTrangNguoiDung
    {
        public int TongTaiKhoan { get; set; }
        public int DangHoatDong { get; set; }
        public int NgungSuDung { get; set; }
        public int LauKhongDangNhap { get; set; }
        public List<NguoiDungQuanLyItem> DanhSach { get; } = new List<NguoiDungQuanLyItem>();
    }

    public sealed class QuyenChonItem : INotifyPropertyChanged
    {
        private bool _isChecked;

        public int Id { get; set; }
        public string Ten { get; set; } = string.Empty;
        public string Ma { get; set; } = string.Empty;
        public string MoTa { get; set; } = string.Empty;

        public string TenHienThi => string.IsNullOrWhiteSpace(Ma) ? Ten : $"{Ten} ({Ma})";

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public sealed class ChiTietPhanQuyenUser
    {
        public List<QuyenChonItem> NhomQuyen { get; } = new List<QuyenChonItem>();
        public List<QuyenChonItem> QuyenChiTiet { get; } = new List<QuyenChonItem>();
        public List<QuyenChonItem> QuyenLinhVuc { get; } = new List<QuyenChonItem>();
    }

    public sealed class QuanLyNguoiDungService : DichVuCoSo
    {
        public async Task<DanhMucNguoiDung> LayDanhMucAsync(CancellationToken ct = default)
        {
            PhanQuyen.BatBuocLaAdmin("xem danh mục quản lý người dùng");
            var dm = new DanhMucNguoiDung();
            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_LayDanhMuc", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
            {
                while (await rd.ReadAsync(ct).ConfigureAwait(false))
                {
                    dm.DonVi.Add(new MaTenMuc
                    {
                        Ma = Chu(rd, 0) ?? string.Empty,
                        Ten = Chu(rd, 1) ?? string.Empty
                    });
                }

                if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                {
                    while (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        dm.PhongBan.Add(new MaTenMuc
                        {
                            Ma = Chu(rd, 0) ?? string.Empty,
                            Ten = Chu(rd, 1) ?? string.Empty
                        });
                    }
                }

                if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                {
                    while (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        dm.NhomQuyen.Add(new LookupItem
                        {
                            Id = Convert.ToInt32(rd.GetValue(0)),
                            Name = Chu(rd, 1) ?? string.Empty
                        });
                    }
                }

                if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                {
                    while (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        dm.QuyenLinhVuc.Add(new LookupItem
                        {
                            Id = Convert.ToInt32(rd.GetValue(0)),
                            Name = Chu(rd, 1) ?? string.Empty
                        });
                    }
                }
            }
            return dm;
        }

        public async Task<KetQuaPhanTrangNguoiDung> LayDanhSachAsync(
            string? tuKhoa, string? idDonVi, int trangThai, int pageNumber = 1, int pageSize = 20, CancellationToken ct = default)
        {
            PhanQuyen.BatBuocLaAdmin("xem danh sách người dùng");
            var kq = new KetQuaPhanTrangNguoiDung();
            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_LayDanhSach", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@tuKhoa", SqlDbType.NVarChar, 100).Value = Db(string.IsNullOrWhiteSpace(tuKhoa) ? null : tuKhoa.Trim());
                cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = Db(string.IsNullOrWhiteSpace(idDonVi) ? null : idDonVi.Trim());
                cmd.Parameters.Add("@trangThai", SqlDbType.Int).Value = trangThai;
                cmd.Parameters.Add("@pageNumber", SqlDbType.Int).Value = pageNumber;
                cmd.Parameters.Add("@pageSize", SqlDbType.Int).Value = pageSize;

                using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    if (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        kq.TongTaiKhoan = SoNguyen(rd, 0) ?? 0;
                        kq.DangHoatDong = SoNguyen(rd, 1) ?? 0;
                        kq.NgungSuDung = SoNguyen(rd, 2) ?? 0;
                        kq.LauKhongDangNhap = SoNguyen(rd, 3) ?? 0;
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        int stt = (pageNumber - 1) * pageSize;
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            kq.DanhSach.Add(new NguoiDungQuanLyItem
                            {
                                Stt = ++stt,
                                IdUser = Convert.ToInt32(rd.GetValue(0)),
                                UserName = Chu(rd, 1) ?? string.Empty,
                                HoTen = Chu(rd, 2) ?? string.Empty,
                                Email = Chu(rd, 3) ?? string.Empty,
                                DienThoai = Chu(rd, 4) ?? string.Empty,
                                IdPhongBan = Chu(rd, 5) ?? string.Empty,
                                TenPhongBan = Chu(rd, 6) ?? string.Empty,
                                DiaChi = Chu(rd, 7) ?? string.Empty,
                                ChucVu = Chu(rd, 8) ?? string.Empty,
                                IdDonVi = Chu(rd, 9) ?? string.Empty,
                                TenDonVi = Chu(rd, 10) ?? string.Empty,
                                NgayTao = rd.IsDBNull(11) ? DateTime.MinValue : Convert.ToDateTime(rd.GetValue(11)),
                                NgungSuDung = !rd.IsDBNull(12) && Convert.ToBoolean(rd.GetValue(12)),
                                IdNhomQuyen = SoNguyen(rd, 13),
                                TenNhomQuyen = Chu(rd, 14) ?? string.Empty,
                                IdQuyenLinhVuc = SoNguyen(rd, 15),
                                TenQuyenLinhVuc = Chu(rd, 16) ?? string.Empty,
                                LanDangNhapCuoi = Ngay(rd, 17),
                                SoNgayKhongDangNhap = SoNguyen(rd, 18) ?? 0
                            });
                        }
                    }
                }
            }
            return kq;
        }

        public Task<int> ThemAsync(NguoiDungQuanLyItem item, string matKhau)
        {
            PhanQuyen.BatBuocLaAdmin("tạo mới tài khoản");
            string hash = BaoMatMatKhau.TaoHash(matKhau);
            return ChayGiaoDichAsync(async (conn, tran) =>
            {
                int newId;
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_Them", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@userName", SqlDbType.VarChar, 50).Value = item.UserName.Trim();
                    cmd.Parameters.Add("@passwordHash", SqlDbType.VarChar, 255).Value = hash;
                    cmd.Parameters.Add("@passwordAlgo", SqlDbType.VarChar, 20).Value = BaoMatMatKhau.ThuatToanChuan;
                    cmd.Parameters.Add("@hoTen", SqlDbType.NVarChar, 100).Value = Db(item.HoTen.Trim());
                    cmd.Parameters.Add("@email", SqlDbType.VarChar, 100).Value = Db(string.IsNullOrWhiteSpace(item.Email) ? null : item.Email.Trim());
                    cmd.Parameters.Add("@dienThoai", SqlDbType.VarChar, 20).Value = Db(string.IsNullOrWhiteSpace(item.DienThoai) ? null : item.DienThoai.Trim());
                    cmd.Parameters.Add("@idPhongBan", SqlDbType.VarChar, 20).Value = item.IdPhongBan.Trim();
                    cmd.Parameters.Add("@diaChi", SqlDbType.NVarChar, 50).Value = item.DiaChi.Trim();
                    cmd.Parameters.Add("@chucVu", SqlDbType.NVarChar, 50).Value = item.ChucVu.Trim();
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = item.IdDonVi.Trim();
                    cmd.Parameters.Add("@ngungSuDung", SqlDbType.Bit).Value = item.NgungSuDung;
                    cmd.Parameters.Add("@idNhomQuyen", SqlDbType.Int).Value = Db(item.IdNhomQuyen);
                    cmd.Parameters.Add("@idQuyenLinhVuc", SqlDbType.Int).Value = Db(item.IdQuyenLinhVuc);
                    object? scalar = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
                    newId = Convert.ToInt32(scalar);
                }

                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Quản lý người dùng", "Thêm mới", "TBLNguoiDung",
                    newId.ToString(CultureInfo.InvariantCulture), $"Tạo tài khoản {item.UserName.Trim()} ({item.HoTen.Trim()})").ConfigureAwait(false);

                return newId;
            });
        }

        public Task CapNhatAsync(NguoiDungQuanLyItem cu, NguoiDungQuanLyItem moi)
        {
            PhanQuyen.BatBuocLaAdmin("cập nhật tài khoản");
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_CapNhat", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = moi.IdUser;
                    cmd.Parameters.Add("@hoTen", SqlDbType.NVarChar, 100).Value = Db(moi.HoTen.Trim());
                    cmd.Parameters.Add("@email", SqlDbType.VarChar, 100).Value = Db(string.IsNullOrWhiteSpace(moi.Email) ? null : moi.Email.Trim());
                    cmd.Parameters.Add("@dienThoai", SqlDbType.VarChar, 20).Value = Db(string.IsNullOrWhiteSpace(moi.DienThoai) ? null : moi.DienThoai.Trim());
                    cmd.Parameters.Add("@idPhongBan", SqlDbType.VarChar, 20).Value = moi.IdPhongBan.Trim();
                    cmd.Parameters.Add("@diaChi", SqlDbType.NVarChar, 50).Value = moi.DiaChi.Trim();
                    cmd.Parameters.Add("@chucVu", SqlDbType.NVarChar, 50).Value = moi.ChucVu.Trim();
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = moi.IdDonVi.Trim();
                    cmd.Parameters.Add("@ngungSuDung", SqlDbType.Bit).Value = moi.NgungSuDung;
                    cmd.Parameters.Add("@idNhomQuyen", SqlDbType.Int).Value = Db(moi.IdNhomQuyen);
                    cmd.Parameters.Add("@idQuyenLinhVuc", SqlDbType.Int).Value = Db(moi.IdQuyenLinhVuc);
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                var thayDoi = new List<string>();
                ThemThayDoiChuoi(thayDoi, "HoTen", cu.HoTen, moi.HoTen);
                ThemThayDoiChuoi(thayDoi, "Email", cu.Email, moi.Email);
                ThemThayDoiChuoi(thayDoi, "DienThoai", cu.DienThoai, moi.DienThoai);
                ThemThayDoiChuoi(thayDoi, "PhongBan", cu.IdPhongBan, moi.IdPhongBan);
                ThemThayDoiChuoi(thayDoi, "DonVi", cu.IdDonVi, moi.IdDonVi);
                ThemThayDoiChuoi(thayDoi, "ChucVu", cu.ChucVu, moi.ChucVu);
                ThemThayDoiChuoi(thayDoi, "DiaChi", cu.DiaChi, moi.DiaChi);
                ThemThayDoiSo(thayDoi, "NhomQuyen", cu.IdNhomQuyen, moi.IdNhomQuyen);
                ThemThayDoiSo(thayDoi, "QuyenLinhVuc", cu.IdQuyenLinhVuc, moi.IdQuyenLinhVuc);
                if (cu.NgungSuDung != moi.NgungSuDung)
                    thayDoi.Add($"NgungSuDung: [{cu.NgungSuDung}] -> [{moi.NgungSuDung}]");

                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Quản lý người dùng", "Cập nhật", "TBLNguoiDung",
                    moi.IdUser.ToString(CultureInfo.InvariantCulture), GhepNoiDungThayDoi($"Cập nhật tài khoản {moi.UserName}", thayDoi)).ConfigureAwait(false);

                return true;
            });
        }

        public Task DatLaiMatKhauAsync(int idUser, string userName, string matKhauMoi)
        {
            PhanQuyen.BatBuocLaAdmin("đặt lại mật khẩu");
            string hash = BaoMatMatKhau.TaoHash(matKhauMoi);
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_DatLaiMatKhau", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                    cmd.Parameters.Add("@passwordHash", SqlDbType.VarChar, 255).Value = hash;
                    cmd.Parameters.Add("@passwordAlgo", SqlDbType.VarChar, 20).Value = BaoMatMatKhau.ThuatToanChuan;
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Quản lý người dùng", "Đặt lại mật khẩu", "TBLNguoiDung",
                    idUser.ToString(CultureInfo.InvariantCulture), $"Đặt lại mật khẩu cho tài khoản {userName}").ConfigureAwait(false);

                return true;
            });
        }

        public Task CapNhatTrangThaiAsync(int idUser, string userName, bool ngungSuDung)
        {
            PhanQuyen.BatBuocLaAdmin("khóa/mở khóa tài khoản");
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_CapNhatTrangThai", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                    cmd.Parameters.Add("@ngungSuDung", SqlDbType.Bit).Value = ngungSuDung;
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran, "Quản lý người dùng", ngungSuDung ? "Khóa tài khoản" : "Mở khóa tài khoản", "TBLNguoiDung",
                    idUser.ToString(CultureInfo.InvariantCulture), $"{(ngungSuDung ? "Khóa" : "Mở khóa")} tài khoản {userName}").ConfigureAwait(false);

                return true;
            });
        }

        public Task XoaAsync(int idUser, string userName)
        {
            PhanQuyen.BatBuocLaAdmin("xóa tài khoản");
            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_Xoa", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(conn, tran, "Quản lý người dùng", "Xóa", "TBLNguoiDung",
                    idUser.ToString(CultureInfo.InvariantCulture), $"Xóa tài khoản {userName}").ConfigureAwait(false);

                return true;
            });
        }

        public async Task<ChiTietPhanQuyenUser> LayChiTietPhanQuyenAsync(int idUser, CancellationToken ct = default)
        {
            PhanQuyen.BatBuocLaAdmin("xem phân quyền người dùng");
            var kq = new ChiTietPhanQuyenUser();

            using (var conn = await MoKetNoiAsync(ct).ConfigureAwait(false))
            using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_LayChiTietPhanQuyen", conn)
            {
                CommandType = CommandType.StoredProcedure,
                CommandTimeout = 30
            })
            {
                cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;

                using (var rd = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                {
                    while (await rd.ReadAsync(ct).ConfigureAwait(false))
                    {
                        kq.NhomQuyen.Add(new QuyenChonItem
                        {
                            Id = Convert.ToInt32(rd.GetValue(0)),
                            Ten = Chu(rd, 1) ?? string.Empty,
                            MoTa = Chu(rd, 2) ?? string.Empty,
                            IsChecked = !rd.IsDBNull(3) && Convert.ToBoolean(rd.GetValue(3))
                        });
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            kq.QuyenChiTiet.Add(new QuyenChonItem
                            {
                                Id = Convert.ToInt32(rd.GetValue(0)),
                                Ten = Chu(rd, 1) ?? string.Empty,
                                Ma = Chu(rd, 2) ?? string.Empty,
                                MoTa = Chu(rd, 3) ?? string.Empty,
                                IsChecked = !rd.IsDBNull(4) && Convert.ToBoolean(rd.GetValue(4))
                            });
                        }
                    }

                    if (await rd.NextResultAsync(ct).ConfigureAwait(false))
                    {
                        while (await rd.ReadAsync(ct).ConfigureAwait(false))
                        {
                            kq.QuyenLinhVuc.Add(new QuyenChonItem
                            {
                                Id = Convert.ToInt32(rd.GetValue(0)),
                                Ten = Chu(rd, 1) ?? string.Empty,
                                Ma = Chu(rd, 2) ?? string.Empty,
                                MoTa = Chu(rd, 3) ?? string.Empty,
                                IsChecked = !rd.IsDBNull(4) && Convert.ToBoolean(rd.GetValue(4))
                            });
                        }
                    }
                }
            }
            return kq;
        }

        public Task LuuPhanQuyenAsync(
            int idUser,
            string userName,
            IEnumerable<int> nhomQuyenIds,
            IEnumerable<int> quyenIds,
            IEnumerable<int> linhVucIds,
            string tomTatThayDoi)
        {
            PhanQuyen.BatBuocLaAdmin("cập nhật phân quyền tài khoản");
            string strNhom = string.Join(",", nhomQuyenIds.Distinct());
            string strQuyen = string.Join(",", quyenIds.Distinct());
            string strLV = string.Join(",", linhVucIds.Distinct());

            return ChayGiaoDichAsync<bool>(async (conn, tran) =>
            {
                using (var cmd = new SqlCommand("sp_QuanLyNguoiDung_LuuPhanQuyen", conn, tran)
                {
                    CommandType = CommandType.StoredProcedure,
                    CommandTimeout = 30
                })
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                    cmd.Parameters.Add("@nhomQuyenIds", SqlDbType.NVarChar, -1).Value = Db(string.IsNullOrEmpty(strNhom) ? null : strNhom);
                    cmd.Parameters.Add("@quyenIds", SqlDbType.NVarChar, -1).Value = Db(string.IsNullOrEmpty(strQuyen) ? null : strQuyen);
                    cmd.Parameters.Add("@linhVucIds", SqlDbType.NVarChar, -1).Value = Db(string.IsNullOrEmpty(strLV) ? null : strLV);
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                await GhiNhatKyTrongGiaoDichAsync(
                    conn, tran,
                    "Quản lý người dùng", "Phân quyền", "TBLPhanQuyen",
                    idUser.ToString(CultureInfo.InvariantCulture),
                    $"Phân quyền tài khoản {userName}: {tomTatThayDoi}").ConfigureAwait(false);

                return true;
            });
        }
    }

    public partial class QuanLyNguoiDung : System.Windows.Controls.UserControl
    {
        private readonly QuanLyNguoiDungService _service = new QuanLyNguoiDungService();
        private List<NguoiDungQuanLyItem> _danhSach = new List<NguoiDungQuanLyItem>();
        private NguoiDungQuanLyItem? _dangChon;
        private ChiTietPhanQuyenUser? _phanQuyenDangChon;
        private bool _dangCapNhatComboPq;
        private bool _dangTaiDanhMuc;
        private int _trangHienTai = 1;
        private int _soDongMoiTrang = 20;
        private int _tongTaiKhoan;
        private int _tongTrang;

        private readonly List<(DataGridColumn Col, System.Windows.Controls.CheckBox CheckBox, string Header)> _tuyChonCot = new();
        private bool _dangDongBoCot;

        private static readonly HashSet<string> CotToiGian = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Tài khoản", "Họ tên", "Nhóm quyền", "Trạng thái", "Thao tác"
        };

        private static readonly HashSet<string> CotCoBan = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Tài khoản", "Họ tên", "Đơn vị", "Phòng ban", "Nhóm quyền",
            "Đăng nhập cuối", "Không ĐN (ngày)", "Trạng thái", "Thao tác"
        };

        private static readonly HashSet<string> CotNhomTaiKhoan = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Tài khoản", "Họ tên", "Đơn vị", "Phòng ban", "Chức vụ"
        };

        private static readonly HashSet<string> CotGiuStyleRieng = new(StringComparer.OrdinalIgnoreCase)
        {
            "STT", "Không ĐN (ngày)", "Trạng thái"
        };

        public QuanLyNguoiDung()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, nutLuu: btnLuu);
            KhoiTaoTuyChonCot();
            ApDungXuongDong(true);
            Loaded += QuanLyNguoiDung_Loaded;
        }

        private async void QuanLyNguoiDung_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= QuanLyNguoiDung_Loaded;
            ApDungPhanQuyenGiaoDien();
            if (!PhanQuyen.YeuCauAdmin("truy cập quản lý người dùng", Window.GetWindow(this)))
            {
                IsEnabled = false;
                return;
            }
            await NapDanhMucAsync();
            await TaiDanhSachAsync();
        }

        private bool CoQuyenQuanTriTaiKhoan()
            => PhanQuyen.LaAdmin;

        private void ApDungPhanQuyenGiaoDien()
        {
            bool choPhep = CoQuyenQuanTriTaiKhoan();
            btnTaoMoi.IsEnabled = choPhep;
            btnLuu.IsEnabled = choPhep;
            btnDatLaiMatKhau.IsEnabled = choPhep;
            btnKhoaMo.IsEnabled = choPhep;
            btnXoa.IsEnabled = choPhep;
        }

        private async Task NapDanhMucAsync()
        {
            _dangTaiDanhMuc = true;
            try
            {
                DanhMucNguoiDung dm = await _service.LayDanhMucAsync();

                var dsLocDV = new List<MaTenMuc> { new MaTenMuc { Ma = string.Empty, Ten = "Tất cả đơn vị" } };
                dsLocDV.AddRange(dm.DonVi);
                cboLocDonVi.ItemsSource = dsLocDV;
                cboLocDonVi.SelectedIndex = 0;

                cboDonVi.ItemsSource = dm.DonVi;
                cboPhongBan.ItemsSource = dm.PhongBan;

                var dsNhom = new List<LookupItem> { new LookupItem { Id = 0, Name = "-- Chưa gán --" } };
                dsNhom.AddRange(dm.NhomQuyen);
                cboNhomQuyen.ItemsSource = dsNhom;

                var dsLV = new List<LookupItem> { new LookupItem { Id = 0, Name = "-- Chưa gán --" } };
                dsLV.AddRange(dm.QuyenLinhVuc);
                cboQuyenLinhVuc.ItemsSource = dsLV;

                DatCheDoThemMoi();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh mục quản lý người dùng.", ex, Window.GetWindow(this));
            }
            finally
            {
                _dangTaiDanhMuc = false;
            }
        }

        private async Task TaiDanhSachAsync(int? chonLaiId = null)
        {
            try
            {
                tbTrangThaiTai.Text = "Đang tải...";
                string? idDonVi = cboLocDonVi.SelectedValue as string;
                int trangThai = -1;
                if (cboLocTrangThai.SelectedItem is ComboBoxItem cbi &&
                    int.TryParse(Convert.ToString(cbi.Tag), out int tt))
                {
                    trangThai = tt;
                }

                if (_trangHienTai < 1) _trangHienTai = 1;

                KetQuaPhanTrangNguoiDung kq = await _service.LayDanhSachAsync(
                    txtTuKhoa.Text, idDonVi, trangThai, _trangHienTai, _soDongMoiTrang);

                _tongTaiKhoan = kq.TongTaiKhoan;
                _tongTrang = _tongTaiKhoan == 0 ? 0 : (int)Math.Ceiling(_tongTaiKhoan / (double)_soDongMoiTrang);

                if (_tongTrang > 0 && _trangHienTai > _tongTrang)
                {
                    _trangHienTai = _tongTrang;
                    kq = await _service.LayDanhSachAsync(
                        txtTuKhoa.Text, idDonVi, trangThai, _trangHienTai, _soDongMoiTrang);
                }

                _danhSach = kq.DanhSach;
                dgNguoiDung.ItemsSource = _danhSach;
                CapNhatThongKe(kq);
                CapNhatPhanTrang();

                tbTrangThaiTai.Text = _tongTaiKhoan == 0
                    ? "0 tài khoản"
                    : $"Hiển thị {_danhSach.Count} / {_tongTaiKhoan:N0} tài khoản";

                if (chonLaiId.HasValue)
                {
                    var muc = _danhSach.FirstOrDefault(x => x.IdUser == chonLaiId.Value);
                    if (muc != null)
                        dgNguoiDung.SelectedItem = muc;
                }
            }
            catch (Exception ex)
            {
                tbTrangThaiTai.Text = "Lỗi tải dữ liệu";
                ThongBao.BaoLoi("Không tải được danh sách người dùng.", ex, Window.GetWindow(this));
            }
        }

        private void CapNhatThongKe(KetQuaPhanTrangNguoiDung kq)
        {
            tbTongTaiKhoan.Text = kq.TongTaiKhoan.ToString("N0", CultureInfo.InvariantCulture);
            tbDangHoatDong.Text = kq.DangHoatDong.ToString("N0", CultureInfo.InvariantCulture);
            tbNgungSuDung.Text = kq.NgungSuDung.ToString("N0", CultureInfo.InvariantCulture);
            tbLauKhongDangNhap.Text = kq.LauKhongDangNhap.ToString("N0", CultureInfo.InvariantCulture);
        }

        private void CapNhatPhanTrang()
        {
            PhanTrang.Ve(pnlSoTrang, tbTongTrang, txtSoTrang, _trangHienTai, _tongTrang, _tongTaiKhoan == 0, BtnSoTrang_Click);
            btnTrangDau.IsEnabled = _tongTrang > 1 && _trangHienTai > 1;
            btnTrangTruoc.IsEnabled = _tongTrang > 1 && _trangHienTai > 1;
            btnTrangSau.IsEnabled = _tongTrang > 1 && _trangHienTai < _tongTrang;
            btnTrangCuoi.IsEnabled = _tongTrang > 1 && _trangHienTai < _tongTrang;
        }

        private async void BtnSoTrang_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && int.TryParse(Convert.ToString(btn.Content), out int trang))
            {
                if (trang == _trangHienTai) return;
                _trangHienTai = trang;
                await TaiDanhSachAsync();
            }
        }

        private async void BtnTrangDau_Click(object sender, RoutedEventArgs e)
        {
            if (_trangHienTai <= 1) return;
            _trangHienTai = 1;
            await TaiDanhSachAsync();
        }

        private async void BtnTrangTruoc_Click(object sender, RoutedEventArgs e)
        {
            if (_trangHienTai <= 1) return;
            _trangHienTai--;
            await TaiDanhSachAsync();
        }

        private async void BtnTrangSau_Click(object sender, RoutedEventArgs e)
        {
            if (_trangHienTai >= _tongTrang) return;
            _trangHienTai++;
            await TaiDanhSachAsync();
        }

        private async void BtnTrangCuoi_Click(object sender, RoutedEventArgs e)
        {
            if (_tongTrang <= 0 || _trangHienTai >= _tongTrang) return;
            _trangHienTai = _tongTrang;
            await TaiDanhSachAsync();
        }

        private void TxtSoTrang_PreviewTextInput(object sender, TextCompositionEventArgs e)
            => NhapLieu.ChiNhapSo(sender, e);

        private async void TxtSoTrang_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (_tongTrang <= 0) return;
            if (!int.TryParse((txtSoTrang.Text ?? string.Empty).Trim(), out int trang)) return;
            if (trang < 1) trang = 1;
            if (trang > _tongTrang) trang = _tongTrang;
            if (trang == _trangHienTai)
            {
                txtSoTrang.Text = _trangHienTai.ToString(CultureInfo.InvariantCulture);
                return;
            }
            _trangHienTai = trang;
            await TaiDanhSachAsync();
        }

        private async void CboSoDong_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangTaiDanhMuc || !IsLoaded) return;
            if (cboSoDong.SelectedItem is ComboBoxItem cbi &&
                int.TryParse(Convert.ToString(cbi.Tag), out int soDong) && soDong > 0)
            {
                if (_soDongMoiTrang == soDong) return;
                _soDongMoiTrang = soDong;
                _trangHienTai = 1;
                await TaiDanhSachAsync();
            }
        }

        private void DatCheDoThemMoi()
        {
            _dangChon = null;
            dgNguoiDung.SelectedItem = null;
            tbTieuDeForm.Text = "Thêm tài khoản mới";
            pnlThongTinHoatDong.Visibility = Visibility.Collapsed;

            txtUserName.IsReadOnly = false;
            txtUserName.Text = string.Empty;
            lblMatKhau.Text = "Mật khẩu *";
            pwdMatKhau.Clear();

            txtHoTen.Text = string.Empty;
            txtEmail.Text = string.Empty;
            txtDienThoai.Text = string.Empty;
            txtChucVu.Text = string.Empty;
            txtDiaChi.Text = string.Empty;
            chkNgungSuDung.IsChecked = false;

            if (cboDonVi.Items.Count > 0) cboDonVi.SelectedIndex = 0;
            if (cboPhongBan.Items.Count > 0) cboPhongBan.SelectedIndex = 0;
            cboNhomQuyen.SelectedValue = 0;
            cboQuyenLinhVuc.SelectedValue = 0;

            btnLuu.Content = "Thêm tài khoản";
            btnKhoaMo.Content = "Khóa / Mở";
            pnlTuyChonTaiKhoan.Visibility = Visibility.Collapsed;
            tbTaiKhoanDangChon.Text = string.Empty;
            DatLaiPanelPhanQuyen();
            CapNhatNutTheoLuaChon();
        }

        private void DatLaiPanelPhanQuyen()
        {
            _phanQuyenDangChon = null;
            cboPqNhomQuyen.ItemsSource = null;
            cboPqNhomQuyen.Text = string.Empty;
            cboPqLinhVuc.ItemsSource = null;
            cboPqLinhVuc.Text = string.Empty;
            cboPqChiTiet.ItemsSource = null;
            cboPqChiTiet.Text = string.Empty;
            pnlNoiDungPhanQuyen.IsEnabled = false;
            btnLuuPhanQuyen.IsEnabled = false;
            tbTaiKhoanPhanQuyen.Text = "Chọn một tài khoản trong danh sách để phân quyền";
            tbTrangThaiPhanQuyen.Text = string.Empty;
        }

        private static void DatTextCombo(System.Windows.Controls.ComboBox cbo, string text)
        {
            cbo.SelectedIndex = -1;
            cbo.Text = text;
            if (cbo.Template?.FindName("PART_EditableTextBox", cbo) is System.Windows.Controls.TextBox tb)
                tb.Text = text;
        }

        private void CapNhatHienThiComboPhanQuyen()
        {
            if (_phanQuyenDangChon == null) return;

            _dangCapNhatComboPq = true;
            try
            {
                string textNhom = string.Join(", ", _phanQuyenDangChon.NhomQuyen.Where(x => x.IsChecked).Select(x => x.Ten));
                string textLV = string.Join(", ", _phanQuyenDangChon.QuyenLinhVuc.Where(x => x.IsChecked).Select(x => x.Ten));

                var dsQuyenChon = _phanQuyenDangChon.QuyenChiTiet.Where(x => x.IsChecked).ToList();
                string textQuyen = dsQuyenChon.Count == _phanQuyenDangChon.QuyenChiTiet.Count && dsQuyenChon.Count > 0
                    ? $"Tất cả ({dsQuyenChon.Count})"
                    : string.Join(", ", dsQuyenChon.Select(x => x.Ten));

                DatTextCombo(cboPqNhomQuyen, textNhom);
                DatTextCombo(cboPqLinhVuc, textLV);
                DatTextCombo(cboPqChiTiet, textQuyen);

                tbTrangThaiPhanQuyen.Text =
                    $"Nhóm: {_phanQuyenDangChon.NhomQuyen.Count(x => x.IsChecked)} · Lĩnh vực: {_phanQuyenDangChon.QuyenLinhVuc.Count(x => x.IsChecked)} · Quyền chi tiết: {dsQuyenChon.Count}";
            }
            finally
            {
                _dangCapNhatComboPq = false;
            }
        }

        private void CboPhanQuyen_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is System.Windows.Controls.ComboBox cbo)
                LoaiDatHelper.XuLyNhanMoDanhSach(cbo, e);
        }

        private void CboPhanQuyen_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangCapNhatComboPq) return;
            if (sender is System.Windows.Controls.ComboBox cbo && cbo.SelectedItem is QuyenChonItem item)
            {
                item.IsChecked = !item.IsChecked;
                Dispatcher.BeginInvoke(new Action(CapNhatHienThiComboPhanQuyen));
            }
        }

        private void CboPhanQuyen_DropDownClosed(object sender, EventArgs e)
            => CapNhatHienThiComboPhanQuyen();

        private void ChkPhanQuyenItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is QuyenChonItem item)
            {
                item.IsChecked = !item.IsChecked;
                e.Handled = true;
                CapNhatHienThiComboPhanQuyen();
            }
        }

        private async Task TaiChiTietPhanQuyenAsync(NguoiDungQuanLyItem item)
        {
            tbTaiKhoanPhanQuyen.Text = $"Phân quyền: {item.UserName} ({item.HoTen})";
            tbTrangThaiPhanQuyen.Text = "Đang tải phân quyền...";
            pnlNoiDungPhanQuyen.IsEnabled = false;
            btnLuuPhanQuyen.IsEnabled = false;

            try
            {
                ChiTietPhanQuyenUser pq = await _service.LayChiTietPhanQuyenAsync(item.IdUser);
                if (_dangChon == null || _dangChon.IdUser != item.IdUser) return;

                _phanQuyenDangChon = pq;
                cboPqNhomQuyen.ItemsSource = pq.NhomQuyen;
                cboPqLinhVuc.ItemsSource = pq.QuyenLinhVuc;
                cboPqChiTiet.ItemsSource = pq.QuyenChiTiet;

                bool choPhep = CoQuyenQuanTriTaiKhoan();
                pnlNoiDungPhanQuyen.IsEnabled = choPhep;
                btnLuuPhanQuyen.IsEnabled = choPhep;
                CapNhatHienThiComboPhanQuyen();
            }
            catch (Exception ex)
            {
                tbTrangThaiPhanQuyen.Text = "Lỗi tải phân quyền";
                ThongBao.BaoLoi("Không tải được chi tiết phân quyền tài khoản.", ex, Window.GetWindow(this));
            }

        }

        private void HienThiLenForm(NguoiDungQuanLyItem item)
        {
            _dangChon = item;
            tbTieuDeForm.Text = $"Chỉnh sửa: {item.UserName}";
            pnlThongTinHoatDong.Visibility = Visibility.Visible;

            tbNgayTao.Text = $"Ngày tạo: {(item.NgayTao == DateTime.MinValue ? "-" : item.NgayTao.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture))}";
            tbLanDangNhap.Text = $"Đăng nhập gần nhất: {item.LanDangNhapCuoiText}";
            tbSoNgayKhongDN.Text = $"Số ngày không đăng nhập: {item.SoNgayKhongDangNhapText}";

            txtUserName.IsReadOnly = true;
            txtUserName.Text = item.UserName;
            lblMatKhau.Text = "Mật khẩu mới (để đặt lại)";
            pwdMatKhau.Clear();

            txtHoTen.Text = item.HoTen;
            txtEmail.Text = item.Email;
            txtDienThoai.Text = item.DienThoai;
            cboDonVi.SelectedValue = item.IdDonVi;
            cboPhongBan.SelectedValue = item.IdPhongBan;
            txtChucVu.Text = item.ChucVu;
            txtDiaChi.Text = item.DiaChi;
            cboNhomQuyen.SelectedValue = item.IdNhomQuyen ?? 0;
            cboQuyenLinhVuc.SelectedValue = item.IdQuyenLinhVuc ?? 0;
            chkNgungSuDung.IsChecked = item.NgungSuDung;

            btnLuu.Content = "Lưu cập nhật";
            btnKhoaMo.Content = item.NgungSuDung ? "Mở khóa" : "Khóa TK";
            tbTaiKhoanDangChon.Text = $"Đang chọn: {item.UserName} — {item.HoTen}";
            pnlTuyChonTaiKhoan.Visibility = Visibility.Visible;
            CapNhatNutTheoLuaChon();
        }

        private void CapNhatNutTheoLuaChon()
        {
            bool choPhep = CoQuyenQuanTriTaiKhoan();
            bool coChon = _dangChon != null;
            btnDatLaiMatKhau.IsEnabled = choPhep && coChon;
            btnKhoaMo.IsEnabled = choPhep && coChon;
            btnXoa.IsEnabled = choPhep && coChon;
        }

        private bool KiemTraQuyenThaoTac(string tenThaoTac) => PhanQuyen.YeuCauAdmin(tenThaoTac, Window.GetWindow(this));

        private NguoiDungQuanLyItem? DocDuLieuForm(out string thongBaoLoi)
        {
            thongBaoLoi = string.Empty;

            string userName = (txtUserName.Text ?? string.Empty).Trim();
            string hoTen = (txtHoTen.Text ?? string.Empty).Trim();
            string chucVu = (txtChucVu.Text ?? string.Empty).Trim();
            string diaChi = (txtDiaChi.Text ?? string.Empty).Trim();
            string idDonVi = Convert.ToString(cboDonVi.SelectedValue) ?? string.Empty;
            string idPhongBan = Convert.ToString(cboPhongBan.SelectedValue) ?? string.Empty;

            if (string.IsNullOrWhiteSpace(userName))
            {
                thongBaoLoi = "Vui lòng nhập tên đăng nhập.";
                txtUserName.Focus();
                return null;
            }
            if (userName.Contains(' '))
            {
                thongBaoLoi = "Tên đăng nhập không được chứa khoảng trắng.";
                txtUserName.Focus();
                return null;
            }
            if (string.IsNullOrWhiteSpace(hoTen))
            {
                thongBaoLoi = "Vui lòng nhập họ và tên.";
                txtHoTen.Focus();
                return null;
            }
            if (string.IsNullOrWhiteSpace(idDonVi))
            {
                thongBaoLoi = "Vui lòng chọn đơn vị.";
                cboDonVi.Focus();
                return null;
            }
            if (string.IsNullOrWhiteSpace(idPhongBan))
            {
                thongBaoLoi = "Vui lòng chọn phòng ban.";
                cboPhongBan.Focus();
                return null;
            }
            if (string.IsNullOrWhiteSpace(chucVu))
            {
                thongBaoLoi = "Vui lòng nhập chức vụ.";
                txtChucVu.Focus();
                return null;
            }
            if (string.IsNullOrWhiteSpace(diaChi))
            {
                thongBaoLoi = "Vui lòng nhập địa chỉ.";
                txtDiaChi.Focus();
                return null;
            }

            int idNhom = cboNhomQuyen.SelectedValue is int n ? n : 0;
            int idLV = cboQuyenLinhVuc.SelectedValue is int lv ? lv : 0;

            return new NguoiDungQuanLyItem
            {
                IdUser = _dangChon?.IdUser ?? 0,
                UserName = userName,
                HoTen = hoTen,
                Email = (txtEmail.Text ?? string.Empty).Trim(),
                DienThoai = (txtDienThoai.Text ?? string.Empty).Trim(),
                IdDonVi = idDonVi,
                IdPhongBan = idPhongBan,
                ChucVu = chucVu,
                DiaChi = diaChi,
                NgungSuDung = chkNgungSuDung.IsChecked == true,
                IdNhomQuyen = idNhom > 0 ? idNhom : (int?)null,
                IdQuyenLinhVuc = idLV > 0 ? idLV : (int?)null
            };
        }

        private async void DgNguoiDung_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgNguoiDung.SelectedItem is NguoiDungQuanLyItem item)
            {
                HienThiLenForm(item);
                await TaiChiTietPhanQuyenAsync(item);
            }
            else
            {
                pnlTuyChonTaiKhoan.Visibility = Visibility.Collapsed;
                tbTaiKhoanDangChon.Text = string.Empty;
            }
        }

        private void BtnMoChinhSua_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null) return;
            tabChiTiet.SelectedIndex = 0;
            txtHoTen.Focus();
        }

        private async void BtnMoPhanQuyen_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null) return;
            tabChiTiet.SelectedItem = tabPhanQuyen;
            if (_phanQuyenDangChon == null)
                await TaiChiTietPhanQuyenAsync(_dangChon);
            else
                Dispatcher.BeginInvoke(new Action(CapNhatHienThiComboPhanQuyen));
        }

        private void BtnDongSua_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is NguoiDungQuanLyItem item)
            {
                dgNguoiDung.SelectedItem = item;
                HienThiLenForm(item);
                tabChiTiet.SelectedIndex = 0;
                txtHoTen.Focus();
            }
        }

        private async void BtnDongPhanQuyen_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement fe && fe.DataContext is NguoiDungQuanLyItem item)
            {
                dgNguoiDung.SelectedItem = item;
                HienThiLenForm(item);
                tabChiTiet.SelectedItem = tabPhanQuyen;
                await TaiChiTietPhanQuyenAsync(item);
            }
        }

        private void BtnChonTatCaQuyen_Click(object sender, RoutedEventArgs e)
        {
            if (_phanQuyenDangChon == null) return;
            foreach (var q in _phanQuyenDangChon.QuyenChiTiet)
                q.IsChecked = true;
            CapNhatHienThiComboPhanQuyen();
        }

        private void BtnBoChonTatCaQuyen_Click(object sender, RoutedEventArgs e)
        {
            if (_phanQuyenDangChon == null) return;
            foreach (var q in _phanQuyenDangChon.QuyenChiTiet)
                q.IsChecked = false;
            CapNhatHienThiComboPhanQuyen();
        }

        private async void BtnLuuPhanQuyen_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null || _phanQuyenDangChon == null) return;
            if (!KiemTraQuyenThaoTac("cập nhật phân quyền tài khoản")) return;

            var nhomIds = _phanQuyenDangChon.NhomQuyen.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var quyenIds = _phanQuyenDangChon.QuyenChiTiet.Where(x => x.IsChecked).Select(x => x.Id).ToList();
            var lvIds = _phanQuyenDangChon.QuyenLinhVuc.Where(x => x.IsChecked).Select(x => x.Id).ToList();

            string tomTat =
                $"Nhóm=[{string.Join(", ", _phanQuyenDangChon.NhomQuyen.Where(x => x.IsChecked).Select(x => x.Ten))}], " +
                $"Lĩnh vực=[{string.Join(", ", _phanQuyenDangChon.QuyenLinhVuc.Where(x => x.IsChecked).Select(x => x.Ten))}], " +
                $"Quyền=[{string.Join(", ", _phanQuyenDangChon.QuyenChiTiet.Where(x => x.IsChecked).Select(x => x.Ma))}]";

            btnLuuPhanQuyen.IsEnabled = false;
            try
            {
                int idUser = _dangChon.IdUser;
                string userName = _dangChon.UserName;

                await _service.LuuPhanQuyenAsync(idUser, userName, nhomIds, quyenIds, lvIds, tomTat);

                if (PhienDangNhap.IdUser == idUser)
                    await PhanQuyen.NapQuyenAsync(idUser, userName);

                tbTrangThaiPhanQuyen.Text =
                    $"Nhóm: {nhomIds.Count} · Lĩnh vực: {lvIds.Count} · Quyền chi tiết: {quyenIds.Count}";

                ThongBao.ThongTin($"Đã lưu phân quyền cho tài khoản '{userName}'.", "Thành công", Window.GetWindow(this));
                await TaiDanhSachAsync(idUser);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không lưu được phân quyền tài khoản.", ex, Window.GetWindow(this));
            }
            finally
            {
                btnLuuPhanQuyen.IsEnabled = CoQuyenQuanTriTaiKhoan() && _dangChon != null;
            }
        }

        private async void BoLoc_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangTaiDanhMuc || !IsLoaded) return;
            _trangHienTai = 1;
            await TaiDanhSachAsync();
        }

        private async void TxtTuKhoa_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                _trangHienTai = 1;
                await TaiDanhSachAsync();
            }
        }

        private async void BtnTimKiem_Click(object sender, RoutedEventArgs e)
        {
            _trangHienTai = 1;
            await TaiDanhSachAsync();
        }

        private async void BtnLamMoi_Click(object sender, RoutedEventArgs e)
        {
            txtTuKhoa.Text = string.Empty;
            cboLocDonVi.SelectedIndex = 0;
            cboLocTrangThai.SelectedIndex = 0;
            _trangHienTai = 1;
            await TaiDanhSachAsync();
        }

        private void BtnTaoMoi_Click(object sender, RoutedEventArgs e)
        {
            if (!KiemTraQuyenThaoTac("tạo mới tài khoản")) return;
            DatCheDoThemMoi();
            txtUserName.Focus();
        }

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            bool laThemMoi = _dangChon == null;
            if (!KiemTraQuyenThaoTac(laThemMoi ? "tạo mới tài khoản" : "cập nhật tài khoản")) return;

            NguoiDungQuanLyItem? duLieu = DocDuLieuForm(out string loi);
            if (duLieu == null)
            {
                ThongBao.CanhBao(loi, "Thiếu thông tin", Window.GetWindow(this));
                return;
            }

            if (!laThemMoi && duLieu.NgungSuDung && PhienDangNhap.IdUser == duLieu.IdUser)
            {
                ThongBao.CanhBao("Không thể tự khóa tài khoản đang đăng nhập.", "Cảnh báo", Window.GetWindow(this));
                return;
            }

            btnLuu.IsEnabled = false;
            try
            {
                if (laThemMoi)
                {
                    string matKhau = pwdMatKhau.Text;
                    if (string.IsNullOrEmpty(matKhau) || matKhau.Length < 6)
                    {
                        ThongBao.CanhBao("Mật khẩu khởi tạo phải có ít nhất 6 ký tự.", "Thiếu thông tin", Window.GetWindow(this));
                        pwdMatKhau.Focus();
                        return;
                    }

                    int idMoi = await _service.ThemAsync(duLieu, matKhau);
                    ThongBao.ThongTin($"Đã tạo tài khoản '{duLieu.UserName}' thành công.", "Thành công", Window.GetWindow(this));
                    await TaiDanhSachAsync(idMoi);
                }
                else
                {
                    await _service.CapNhatAsync(_dangChon!, duLieu);
                    ThongBao.ThongTin($"Đã cập nhật tài khoản '{duLieu.UserName}'.", "Thành công", Window.GetWindow(this));
                    await TaiDanhSachAsync(duLieu.IdUser);
                }
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không lưu được thông tin tài khoản.", ex, Window.GetWindow(this));
            }
            finally
            {
                btnLuu.IsEnabled = CoQuyenQuanTriTaiKhoan();
            }
        }

        private async void BtnDatLaiMatKhau_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null) return;
            if (!KiemTraQuyenThaoTac("đặt lại mật khẩu")) return;

            string matKhauMoi = pwdMatKhau.Text;
            if (string.IsNullOrEmpty(matKhauMoi) || matKhauMoi.Length < 6)
            {
                ThongBao.CanhBao("Nhập mật khẩu mới (ít nhất 6 ký tự) vào ô Mật khẩu trước khi bấm Đặt lại MK.", "Thiếu thông tin", Window.GetWindow(this));
                pwdMatKhau.Focus();
                return;
            }

            if (!ThongBao.XacNhan($"Đặt lại mật khẩu cho tài khoản '{_dangChon.UserName}'?", "Xác nhận", MessageBoxImage.Question, Window.GetWindow(this)))
                return;

            try
            {
                await _service.DatLaiMatKhauAsync(_dangChon.IdUser, _dangChon.UserName, matKhauMoi);
                pwdMatKhau.Clear();
                ThongBao.ThongTin($"Đã đặt lại mật khẩu cho tài khoản '{_dangChon.UserName}'.", "Thành công", Window.GetWindow(this));
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đặt lại được mật khẩu.", ex, Window.GetWindow(this));
            }
        }

        private async void BtnKhoaMo_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null) return;
            if (!KiemTraQuyenThaoTac("khóa/mở khóa tài khoản")) return;

            bool khoaMoi = !_dangChon.NgungSuDung;
            if (khoaMoi && PhienDangNhap.IdUser == _dangChon.IdUser)
            {
                ThongBao.CanhBao("Không thể tự khóa tài khoản đang đăng nhập.", "Cảnh báo", Window.GetWindow(this));
                return;
            }

            string hanhDong = khoaMoi ? "khóa" : "mở khóa";
            if (!ThongBao.XacNhan($"Bạn có chắc muốn {hanhDong} tài khoản '{_dangChon.UserName}'?", "Xác nhận", MessageBoxImage.Question, Window.GetWindow(this)))
                return;

            try
            {
                int id = _dangChon.IdUser;
                await _service.CapNhatTrangThaiAsync(id, _dangChon.UserName, khoaMoi);
                await TaiDanhSachAsync(id);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không cập nhật được trạng thái tài khoản.", ex, Window.GetWindow(this));
            }
        }

        private async void BtnXoa_Click(object sender, RoutedEventArgs e)
        {
            if (_dangChon == null) return;
            if (!KiemTraQuyenThaoTac("xóa tài khoản")) return;

            if (PhienDangNhap.IdUser == _dangChon.IdUser)
            {
                ThongBao.CanhBao("Không thể xóa tài khoản đang đăng nhập.", "Cảnh báo", Window.GetWindow(this));
                return;
            }

            if (!ThongBao.XacNhan($"Xóa tài khoản '{_dangChon.UserName}' ({_dangChon.HoTen})?", "Xác nhận xóa", MessageBoxImage.Warning, Window.GetWindow(this)))
                return;

            try
            {
                await _service.XoaAsync(_dangChon.IdUser, _dangChon.UserName);
                DatCheDoThemMoi();
                await TaiDanhSachAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không xóa được tài khoản.", ex, Window.GetWindow(this));
            }
        }

        #region Tùy chỉnh hiển thị cột & xuống dòng

        private void KhoiTaoTuyChonCot()
        {
            pnlCotTaiKhoan.Children.Clear();
            pnlCotQuyenTrangThai.Children.Clear();
            _tuyChonCot.Clear();

            var chkStyle = TryFindResource("CustomFlatCheckBox") as Style;

            for (int i = 0; i < dgNguoiDung.Columns.Count; i++)
            {
                var col = dgNguoiDung.Columns[i];
                string header = col.Header?.ToString()?.Trim() ?? $"Cột {i + 1}";

                var cb = new System.Windows.Controls.CheckBox
                {
                    Content = header,
                    IsChecked = col.Visibility == Visibility.Visible,
                    Margin = new Thickness(0, 3, 0, 3),
                    FontSize = 12.5,
                    Tag = col
                };
                if (chkStyle != null) cb.Style = chkStyle;

                cb.Checked += ChkCot_Changed;
                cb.Unchecked += ChkCot_Changed;

                if (CotNhomTaiKhoan.Contains(header))
                    pnlCotTaiKhoan.Children.Add(cb);
                else
                    pnlCotQuyenTrangThai.Children.Add(cb);

                _tuyChonCot.Add((col, cb, header));
            }

            CapNhatDemCot();
        }

        private void BtnChonCot_Click(object sender, RoutedEventArgs e)
        {
            popChonCot.IsOpen = !popChonCot.IsOpen;
        }

        private void ChkCot_Changed(object sender, RoutedEventArgs e)
        {
            if (_dangDongBoCot) return;
            if (sender is System.Windows.Controls.CheckBox cb && cb.Tag is DataGridColumn col)
            {
                col.Visibility = cb.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                CapNhatDemCot();
            }
        }

        private void BtnCotCoBan_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(CotCoBan);

        private void BtnCotTatCa_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(null);

        private void BtnCotToiGian_Click(object sender, RoutedEventArgs e) => ApDungNhomCot(CotToiGian);  

        private void ApDungNhomCot(HashSet<string>? choPhep)
        {
            _dangDongBoCot = true;
            try
            {
                foreach (var (col, cb, header) in _tuyChonCot)
                {
                    bool hien = choPhep == null || choPhep.Contains(header);
                    col.Visibility = hien ? Visibility.Visible : Visibility.Collapsed;
                    cb.IsChecked = hien;
                }
            }
            finally
            {
                _dangDongBoCot = false;
            }
            CapNhatDemCot();
        }

        private void CapNhatDemCot()
        {
            int tong = _tuyChonCot.Count;
            int dangHien = _tuyChonCot.Count(x => x.Col.Visibility == Visibility.Visible);
            tbDemCotChon.Text = $"{dangHien} / {tong} cột";
            btnChonCot.Content = $"☷ Hiển thị cột ({dangHien}/{tong}) ▾";
        }

        private void ChkXuongDong_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            ApDungXuongDong(chkXuongDong.IsChecked == true);
        }

        private void ApDungXuongDong(bool xuongDong)
        {
            var styleKey = xuongDong ? "CellWrapTextStyle" : "CellSingleLineTextStyle";
            var cellStyle = TryFindResource(styleKey) as Style;

            dgNguoiDung.RowHeight = xuongDong ? double.NaN : 34;

            if (cellStyle != null)
            {
                foreach (var col in dgNguoiDung.Columns)
                {
                    if (col is DataGridTextColumn textCol)
                    {
                        string header = textCol.Header?.ToString()?.Trim() ?? string.Empty;
                        if (CotGiuStyleRieng.Contains(header)) continue;
                        textCol.ElementStyle = cellStyle;
                    }
                }
            }

            if (dgNguoiDung.ItemsSource != null)
            {
                dgNguoiDung.Items.Refresh();
            }
        }

        #endregion
    }
}
