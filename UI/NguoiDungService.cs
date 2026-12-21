#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace UI
{
    #region Models người dùng & phiên

    public sealed class NguoiDungPhien
    {
        public int IdUser { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string DienThoai { get; set; } = string.Empty;
        public string IdPhongBan { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public string ChucVu { get; set; } = string.Empty;
        public string IdDonVi { get; set; } = string.Empty;
        public string TenDonVi { get; set; } = string.Empty;

        public string TenHienThi => string.IsNullOrWhiteSpace(HoTen) ? UserName : HoTen;
    }

    public sealed class KetQuaDangNhap
    {
        public bool ThanhCong { get; set; }
        public string ThongBao { get; set; } = string.Empty;
        public NguoiDungPhien? NguoiDung { get; set; }
    }

    #endregion

    #region Phiên đăng nhập hiện tại

    public static class PhienDangNhap
    {
        private static readonly object _khoa = new object();
        private static NguoiDungPhien? _hienTai;

        public static NguoiDungPhien? HienTai
        {
            get { lock (_khoa) return _hienTai; }
        }

        public static int? IdUser => HienTai?.IdUser;
        public static string UserName => HienTai?.UserName ?? string.Empty;
        public static string HoTenHienThi => HienTai?.TenHienThi ?? string.Empty;
        public static string IdDonVi => HienTai?.IdDonVi ?? string.Empty;
        public static bool DaDangNhap => HienTai != null;

        public static void DatPhien(NguoiDungPhien nguoiDung)
        {
            if (nguoiDung == null) throw new ArgumentNullException(nameof(nguoiDung));
            lock (_khoa) _hienTai = nguoiDung;
            PhamViDonVi.XoaCacheKhiDoiPhien();
        }

        public static void XoaPhien()
        {
            lock (_khoa) _hienTai = null;
            PhanQuyen.XoaQuyen();
            PhamViDonVi.XoaCacheKhiDoiPhien();
        }
    }

    #endregion

    #region Mã hóa & kiểm tra mật khẩu

    public static class BaoMatMatKhau
    {
        public const string ThuatToanChuan = "PBKDF2";
        private const int SoVongLap = 100000;
        private const int DoDaiSalt = 16;
        private const int DoDaiHash = 32;

        public static string TaoHash(string matKhau)
        {
            if (string.IsNullOrEmpty(matKhau))
                throw new ArgumentException("Mật khẩu không được để trống.", nameof(matKhau));

            byte[] salt = RandomNumberGenerator.GetBytes(DoDaiSalt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(matKhau),
                salt,
                SoVongLap,
                HashAlgorithmName.SHA256,
                DoDaiHash);

            return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
        }

        public static bool KiemTraMatKhau(string matKhauNhap, string hashLuu, string algo, out bool canNangCapHash)
        {
            canNangCapHash = false;
            if (string.IsNullOrEmpty(matKhauNhap) || string.IsNullOrWhiteSpace(hashLuu))
                return false;

            string thuatToan = (algo ?? string.Empty).Trim().ToUpperInvariant();
            string luu = hashLuu.Trim();

            if (thuatToan == ThuatToanChuan)
                return KiemTraPbkdf2(matKhauNhap, luu);

            if (thuatToan == "SHA256")
            {
                bool ok = KiemTraSha256(matKhauNhap, luu);
                canNangCapHash = ok;
                return ok;
            }

            bool khop = SoSanhHangSoThoiGian(matKhauNhap, luu)
                || (luu.Length == 64 && KiemTraSha256(matKhauNhap, luu))
                || (luu.Length == 32 && KiemTraMd5Hex(matKhauNhap, luu));

            canNangCapHash = khop;
            return khop;
        }

        private static bool KiemTraPbkdf2(string matKhauNhap, string hashLuu)
        {
            string[] parts = hashLuu.Split(':');
            if (parts.Length != 2) return false;

            try
            {
                byte[] salt = Convert.FromBase64String(parts[0]);
                byte[] expected = Convert.FromBase64String(parts[1]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                    Encoding.UTF8.GetBytes(matKhauNhap),
                    salt,
                    SoVongLap,
                    HashAlgorithmName.SHA256,
                    expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch
            {
                return false;
            }
        }

        private static bool KiemTraSha256(string matKhauNhap, string hashLuu)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(matKhauNhap));
            string hex = Convert.ToHexString(bytes);
            string b64 = Convert.ToBase64String(bytes);
            return SoSanhHangSoThoiGian(hex, hashLuu.ToUpperInvariant())
                || SoSanhHangSoThoiGian(b64, hashLuu);
        }

        private static bool KiemTraMd5Hex(string matKhauNhap, string hashLuu)
        {
            byte[] bytes = MD5.HashData(Encoding.UTF8.GetBytes(matKhauNhap));
            string hex = Convert.ToHexString(bytes);
            return SoSanhHangSoThoiGian(hex, hashLuu.ToUpperInvariant());
        }

        private static bool SoSanhHangSoThoiGian(string a, string b)
        {
            byte[] ba = Encoding.UTF8.GetBytes(a);
            byte[] bb = Encoding.UTF8.GetBytes(b);
            return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
        }
    }

    #endregion

    #region Người dùng & nhật ký thao tác

    public sealed class NguoiDungService : DichVuCoSo
    {
        private static class TenSp
        {
            public const string LayTheoTenDangNhap = "sp_NguoiDung_LayTheoTenDangNhap";
            public const string CapNhatMatKhau = "sp_NguoiDung_CapNhatMatKhau";
        }

        private sealed class TaiKhoanRow
        {
            public NguoiDungPhien Phien { get; set; } = new NguoiDungPhien();
            public string PasswordHash { get; set; } = string.Empty;
            public string PasswordAlgo { get; set; } = string.Empty;
            public bool Xoa { get; set; }
            public bool NgungSuDung { get; set; }
        }

        private Task<List<TaiKhoanRow>> LayTaiKhoanAsync(string tenDangNhap)
        {
            return DocDanhSachAsync(TenSp.LayTheoTenDangNhap,
                cmd => cmd.Parameters.Add("@userName", SqlDbType.VarChar, 50).Value = tenDangNhap.Trim(),
                rd => new TaiKhoanRow
                {
                    Phien = new NguoiDungPhien
                    {
                        IdUser = Convert.ToInt32(rd.GetValue(0)),
                        UserName = Chu(rd, 1) ?? string.Empty,
                        HoTen = Chu(rd, 4) ?? string.Empty,
                        Email = Chu(rd, 5) ?? string.Empty,
                        DienThoai = Chu(rd, 6) ?? string.Empty,
                        IdPhongBan = Chu(rd, 9) ?? string.Empty,
                        DiaChi = Chu(rd, 10) ?? string.Empty,
                        ChucVu = Chu(rd, 11) ?? string.Empty,
                        IdDonVi = Chu(rd, 12) ?? string.Empty,
                        TenDonVi = Chu(rd, 13) ?? string.Empty
                    },
                    PasswordHash = Chu(rd, 2) ?? string.Empty,
                    PasswordAlgo = Chu(rd, 3) ?? string.Empty,
                    Xoa = !rd.IsDBNull(7) && Convert.ToBoolean(rd.GetValue(7)),
                    NgungSuDung = !rd.IsDBNull(8) && Convert.ToBoolean(rd.GetValue(8))
                });
        }

        public async Task<KetQuaDangNhap> DangNhapAsync(string tenDangNhap, string matKhau)
        {
            string user = (tenDangNhap ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(matKhau))
            {
                return new KetQuaDangNhap
                {
                    ThanhCong = false,
                    ThongBao = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu."
                };
            }

            List<TaiKhoanRow> ds = await LayTaiKhoanAsync(user);
            TaiKhoanRow? tk = ds.FirstOrDefault();

            if (tk == null || tk.Xoa)
            {
                await GhiNhatKyAnToanAsync("Hệ thống", "Đăng nhập thất bại", "TBLNguoiDung", user, "Không tìm thấy tài khoản", null, user, null);
                return new KetQuaDangNhap
                {
                    ThanhCong = false,
                    ThongBao = "Tên đăng nhập hoặc mật khẩu không đúng."
                };
            }

            if (tk.NgungSuDung)
            {
                await GhiNhatKyAnToanAsync("Hệ thống", "Đăng nhập bị chặn", "TBLNguoiDung", tk.Phien.IdUser.ToString(), "Tài khoản đã ngừng sử dụng", tk.Phien.IdUser, tk.Phien.UserName, tk.Phien.IdDonVi);
                return new KetQuaDangNhap
                {
                    ThanhCong = false,
                    ThongBao = "Tài khoản này đã ngừng sử dụng. Vui lòng liên hệ quản trị viên."
                };
            }

            if (!BaoMatMatKhau.KiemTraMatKhau(matKhau, tk.PasswordHash, tk.PasswordAlgo, out bool canNangCapHash))
            {
                await GhiNhatKyAnToanAsync("Hệ thống", "Đăng nhập thất bại", "TBLNguoiDung", tk.Phien.IdUser.ToString(), "Sai mật khẩu", tk.Phien.IdUser, tk.Phien.UserName, tk.Phien.IdDonVi);
                return new KetQuaDangNhap
                {
                    ThanhCong = false,
                    ThongBao = "Tên đăng nhập hoặc mật khẩu không đúng."
                };
            }

            if (canNangCapHash)
            {
                string hashMoi = BaoMatMatKhau.TaoHash(matKhau);
                await ThucThiAsync(TenSp.CapNhatMatKhau, cmd =>
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = tk.Phien.IdUser;
                    cmd.Parameters.Add("@passwordHash", SqlDbType.VarChar, 255).Value = hashMoi;
                    cmd.Parameters.Add("@passwordAlgo", SqlDbType.VarChar, 20).Value = BaoMatMatKhau.ThuatToanChuan;
                });
            }

            PhienDangNhap.DatPhien(tk.Phien);
            await PhanQuyen.NapQuyenAsync(tk.Phien.IdUser, tk.Phien.UserName);
            await GhiNhatKyAnToanAsync("Hệ thống", "Đăng nhập", "TBLNguoiDung", tk.Phien.IdUser.ToString(), $"Đăng nhập thành công ({tk.Phien.TenHienThi})");

            return new KetQuaDangNhap
            {
                ThanhCong = true,
                NguoiDung = tk.Phien
            };
        }

        public async Task<(bool ThanhCong, string ThongBao)> DoiMatKhauAsync(int idUser, string userName, string matKhauCu, string matKhauMoi)
        {
            if (string.IsNullOrEmpty(matKhauCu) || string.IsNullOrEmpty(matKhauMoi))
                return (false, "Vui lòng nhập đầy đủ mật khẩu hiện tại và mật khẩu mới.");

            if (matKhauMoi.Length < 6)
                return (false, "Mật khẩu mới phải có ít nhất 6 ký tự.");

            if (matKhauCu == matKhauMoi)
                return (false, "Mật khẩu mới phải khác mật khẩu hiện tại.");

            TaiKhoanRow? tk = (await LayTaiKhoanAsync(userName)).FirstOrDefault();
            if (tk == null || tk.Phien.IdUser != idUser || tk.Xoa || tk.NgungSuDung)
                return (false, "Tài khoản không hợp lệ hoặc đã ngừng sử dụng.");

            if (!BaoMatMatKhau.KiemTraMatKhau(matKhauCu, tk.PasswordHash, tk.PasswordAlgo, out _))
                return (false, "Mật khẩu hiện tại không đúng.");

            string hashMoi = BaoMatMatKhau.TaoHash(matKhauMoi);
            await ThucThiAsync(TenSp.CapNhatMatKhau, cmd =>
            {
                cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = idUser;
                cmd.Parameters.Add("@passwordHash", SqlDbType.VarChar, 255).Value = hashMoi;
                cmd.Parameters.Add("@passwordAlgo", SqlDbType.VarChar, 20).Value = BaoMatMatKhau.ThuatToanChuan;
            });

            await GhiNhatKyAnToanAsync("Hệ thống", "Đổi mật khẩu", "TBLNguoiDung", idUser.ToString(), "Người dùng tự đổi mật khẩu");
            return (true, "Đổi mật khẩu thành công.");
        }

        public async Task DangXuatAsync()
        {
            if (PhienDangNhap.DaDangNhap)
            {
                await GhiNhatKyAnToanAsync("Hệ thống", "Đăng xuất", "TBLNguoiDung", PhienDangNhap.IdUser?.ToString(), "Đăng xuất khỏi hệ thống");
            }
            PhienDangNhap.XoaPhien();
        }

        private async Task GhiNhatKyAnToanAsync(
            string chucNang,
            string hanhDong,
            string? doiTuong,
            string? maDoiTuong,
            string? noiDung,
            int? idUser,
            string? userName,
            string? idDonVi)
        {
            try
            {
                await ThucThiAsync("sp_NhatKyHeThong_Ghi", cmd =>
                {
                    cmd.Parameters.Add("@idUser", SqlDbType.Int).Value = Db(idUser);
                    cmd.Parameters.Add("@userName", SqlDbType.VarChar, 50).Value = Db(userName);
                    cmd.Parameters.Add("@idDonVi", SqlDbType.VarChar, 5).Value = Db(idDonVi);
                    cmd.Parameters.Add("@tenMay", SqlDbType.NVarChar, 100).Value = Db(Environment.MachineName);
                    cmd.Parameters.Add("@chucNang", SqlDbType.NVarChar, 100).Value = chucNang;
                    cmd.Parameters.Add("@hanhDong", SqlDbType.NVarChar, 50).Value = hanhDong;
                    cmd.Parameters.Add("@doiTuong", SqlDbType.NVarChar, 100).Value = Db(doiTuong);
                    cmd.Parameters.Add("@maDoiTuong", SqlDbType.NVarChar, 100).Value = Db(maDoiTuong);
                    cmd.Parameters.Add("@noiDung", SqlDbType.NVarChar, 1000).Value = Db(noiDung);
                });
            }
            catch
            {
            }
        }

        public async Task GhiNhatKyAnToanAsync(string chucNang, string hanhDong, string? doiTuong = null, string? maDoiTuong = null, string? noiDung = null)
        {
            try
            {
                await GhiNhatKyThaoTacAsync(chucNang, hanhDong, doiTuong, maDoiTuong, noiDung).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLogger.LogWarning($"GhiNhatKyAnToanAsync ({chucNang}/{hanhDong}) thất bại", ex);
            }
        }

        public static void GhiNhatKyNen(string chucNang, string hanhDong, string? doiTuong = null, string? maDoiTuong = null, string? noiDung = null)
        {
            _ = new NguoiDungService().GhiNhatKyAnToanAsync(chucNang, hanhDong, doiTuong, maDoiTuong, noiDung);
        }
    }

    #endregion
}
