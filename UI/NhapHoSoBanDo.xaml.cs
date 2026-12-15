#nullable disable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace UI
{
    public partial class NhapHoSoBanDo : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu và thuộc tính

        private HoSoBanDoService _banDoService;
        private HoSoService _danhMucService;
        private readonly DvhcBoLoc _dvhc = new DvhcBoLoc();
        private bool _dangNap;
        private bool _daNap;

        public string TienTo { get; set; } = CauHinh.TienToMaHoSo;
        public int? IdUser { get; set; }

        #endregion

        #region Khởi tạo & Nạp danh mục

        public NhapHoSoBanDo()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtTapBDSo, nutLuu: btnLuu);
            Loaded += async (s, e) =>
            {
                if (_daNap) return;
                _daNap = true;
                await NapDanhMucAsync();
            };
            cboTinhCu.SelectionChanged += CboTinhCu_SelectionChanged;
            cboHuyenCu.SelectionChanged += CboHuyenCu_SelectionChanged;
            cboDVHCCu.SelectionChanged += CboDVHCCu_SelectionChanged;
            cboKho.SelectionChanged += CboKho_SelectionChanged;
            cboKe.SelectionChanged += CboKe_SelectionChanged;
        }

        private async Task NapDanhMucAsync()
        {
            _dangNap = true;
            try
            {
                _banDoService = new HoSoBanDoService(TienTo);
                _danhMucService = new HoSoService(TienTo);

                var tLoai = _danhMucService.LoaiHSAsync(null);
                var tKho = _danhMucService.KhoAsync();
                var tThoiHan = _danhMucService.ThoiHanAsync();
                var tPhamVi = _danhMucService.PhamViCungCapAsync();
                var tDvhc = _danhMucService.DVHCTatCaAsync();
                var tTinhTrang = _danhMucService.TinhTrangHSAsync();

                await Task.WhenAll(tLoai, tKho, tThoiHan, tPhamVi, tDvhc, tTinhTrang);

                GiaoDien.Nap(cboLoaiHS, tLoai.Result);
                GiaoDien.Nap(cboKho, tKho.Result);
                GiaoDien.Nap(cboKe, null);
                GiaoDien.Nap(cboNgan, null);
                GiaoDien.Nap(cboThoiHan, tThoiHan.Result);
                GiaoDien.Nap(cboPhamVi, tPhamVi.Result);
                GiaoDien.Nap(cboDisk, null);

                _dvhc.Nap(tDvhc.Result);
                GiaoDien.Nap(cboTinhCu, _dvhc.TinhCu);
                GiaoDien.Nap(cboHuyenCu, null);
                GiaoDien.Nap(cboDVHCCu, null);
                GiaoDien.Nap(cboTinh, _dvhc.TinhMoi);
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh mục từ CSDL.", ex);
            }
            finally { _dangNap = false; }
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Xã mới)

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            GiaoDien.Nap(cboHuyenCu, _dvhc.HuyenCu(cboTinhCu.SelectedValue as string));
            GiaoDien.Nap(cboDVHCCu, null);
        }

        private void CboHuyenCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
            GiaoDien.Nap(cboDVHCCu, huyen == null ? null : _dvhc.XaCu(huyen.MaHuyen));
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            var xaCu = cboDVHCCu.SelectedItem as DvhcCuItem;
            if (xaCu == null)
            {
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
                return;
            }
            var ds = _dvhc.DvhcTuongUng(xaCu.Id);
            GiaoDien.Nap(cboDVHC, ds.Count == 0 ? _dvhc.TatCaDvhc : ds);
            if (ds.Count == 1) cboDVHC.SelectedIndex = 0;
        }

        #endregion

        #region Vị trí lưu trữ: Kho -> Kệ -> Ngăn

        private async void CboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _danhMucService == null) return;
            _dangNap = true;
            try
            {
                int? id = cboKho.SelectedValue as int?;
                GiaoDien.Nap(cboKe, id.HasValue ? await _danhMucService.KeAsync(id.Value) : null);
                GiaoDien.Nap(cboNgan, null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách kệ.", ex); }
            finally { _dangNap = false; }
        }

        private async void CboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _danhMucService == null) return;
            _dangNap = true;
            try
            {
                int? id = cboKe.SelectedValue as int?;
                GiaoDien.Nap(cboNgan, id.HasValue ? await _danhMucService.NganAsync(id.Value) : null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách ngăn.", ex); }
            finally { _dangNap = false; }
        }

        #endregion

        #region Lưu hồ sơ

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            if (_banDoService == null)
            {
                ThongBao.CanhBao("Chưa kết nối được CSDL. Vui lòng thử tải lại form.");
                return;
            }

            HoSoBanDoInput input = ThuThapDuLieu();
            if (input == null) return;

            btnLuu.IsEnabled = false;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                input.IdUser = IdUser ?? PhienDangNhap.IdUser;

                await _banDoService.LuuAsync(input);
                ThongBao.ThongTin("Lưu hồ sơ thành công.\nMã hồ sơ: " + input.MaHoSo);
                txtKetQua.Text = "Mã hồ sơ vừa lưu: " + input.MaHoSo;
                XoaTatCaForm();
            }
            catch (Exception ex) { ThongBao.BaoLoi("Lỗi, chưa lưu được hồ sơ bản đồ.", ex); }
            finally
            {
                System.Windows.Input.Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
            }
        }

        private HoSoBanDoInput ThuThapDuLieu()
        {
            var loai = cboLoaiHS.SelectedValue as int?;
            var ngan = cboNgan.SelectedValue as int?;
            var phamVi = cboPhamVi.SelectedValue as int?;
            var thoiHan = cboThoiHan.SelectedValue as int?;
            string dvhcCu = cboDVHCCu.SelectedValue as string;
            string dvhc = cboDVHC.SelectedValue as string;
            string tieuDe = txtTieuDeNoiDungBD.Text.Trim();
            if (!loai.HasValue) { ThongBao.BaoThieu("Vui lòng chọn Loại hồ sơ.", cboLoaiHS); return null; }
            if (!ngan.HasValue) { ThongBao.BaoThieu("Vui lòng chọn Ngăn lưu trữ.", cboNgan); return null; }
            if (string.IsNullOrWhiteSpace(dvhcCu)) { ThongBao.BaoThieu("Vui lòng chọn Xã/Phường cũ.", cboDVHCCu); return null; }
            if (string.IsNullOrWhiteSpace(dvhc)) { ThongBao.BaoThieu("Vui lòng chọn Xã/Phường hiện tại.", cboDVHC); return null; }
            if (string.IsNullOrWhiteSpace(tieuDe)) { ThongBao.BaoThieu("Vui lòng nhập Tiêu đề nội dung bản đồ.", txtTieuDeNoiDungBD); return null; }
            if (tieuDe.Length > CauHinh.DoDaiToiDaTenHoSo)
            {
                ThongBao.BaoThieu("Tiêu đề nội dung bản đồ tối đa " + CauHinh.DoDaiToiDaTenHoSo + " ký tự.", txtTieuDeNoiDungBD);
                return null;
            }
            if (!phamVi.HasValue) { ThongBao.BaoThieu("Vui lòng chọn phạm vi cung cấp.", cboPhamVi); return null; }
            if (!thoiHan.HasValue) { ThongBao.BaoThieu("Vui lòng chọn thời gian bảo quản.", cboThoiHan); return null; }

            var input = new HoSoBanDoInput
            {
                IdLoaiHS = loai.Value,
                IdNgan = ngan.Value,
                IdDVHCCu = dvhcCu,
                IdDVHC = dvhc,
                TieuDe = tieuDe,
                IdPhamViCC = phamVi.Value,
                IdThoiHan = thoiHan.Value,
                NgayTaiLieu = dpNgayTaiLieu.SelectedDate,
                NgayDoVe = dpNgayDoVe.SelectedDate,
                TapBDSo = txtTapBDSo.Text.Trim(),
                SoDia = txtSoDia.Text.Trim(),
                GhiChu = txtGhiChu.Text.Trim(),
            };
            return input;
        }

        #endregion

        #region Làm mới & Xóa form

        private void btnLamMoi_Click(object sender, RoutedEventArgs e)
        {
            XoaTatCaForm();
            txtKetQua.Text = "";
        }

        private void XoaTatCaForm()
        {
            _dangNap = true;
            try
            {
                txtTapBDSo.Clear();
                txtSoDia.Clear();
                txtGhiChu.Clear();
                txtTieuDeNoiDungBD.Clear();
                dpNgayTaiLieu.SelectedDate = null;
                dpNgayDoVe.SelectedDate = null;

                cboLoaiHS.SelectedIndex = -1;
                cboPhamVi.SelectedIndex = -1;
                cboThoiHan.SelectedIndex = -1;
                cboKho.SelectedIndex = -1;
                cboTinh.SelectedIndex = -1;
                cboTinhCu.SelectedIndex = -1;

                GiaoDien.Nap(cboHuyenCu, null);
                GiaoDien.Nap(cboDVHCCu, null);
                GiaoDien.Nap(cboKe, null);
                GiaoDien.Nap(cboNgan, null);
                GiaoDien.Nap(cboDisk, null);

                if (_dvhc.DaNap) GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
                cboDVHC.SelectedIndex = -1;
            }
            finally { _dangNap = false; }

            cboLoaiHS.Focus();
        }

        #endregion

    }
}