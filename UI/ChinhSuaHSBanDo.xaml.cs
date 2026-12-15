#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace UI
{

    public partial class ChinhSuaHSBanDo : Window
    {
        #region Trường dữ liệu

        private readonly int _idHoSoBD;
        private readonly HoSoBanDoService _banDo = new HoSoBanDoService();
        private readonly HoSoService _danhMuc = new HoSoService();
        private readonly DvhcBoLoc _dvhc = new DvhcBoLoc();
        private bool _dangNap;
        private bool _daNap;

        #endregion

        #region Khởi tạo & Nạp dữ liệu

        public ChinhSuaHSBanDo(int idHoSoBD)
        {
            InitializeComponent();
            _idHoSoBD = idHoSoBD;
            btnLuu.IsEnabled = false;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtTapBDSo, nutLuu: btnLuu);

            Loaded += async (s, e) =>
            {
                if (DesignerProperties.GetIsInDesignMode(this) || _daNap) return;
                _daNap = true;
                await NapAsync();
            };
        }

        private async Task NapAsync()
        {
            _dangNap = true;
            try
            {
                var tLoai = _danhMuc.LoaiHSAsync(null);
                var tKho = _danhMuc.KhoAsync();
                var tThoiHan = _danhMuc.ThoiHanAsync();
                var tPhamVi = _danhMuc.PhamViCungCapAsync();
                var tDvhc = _danhMuc.DVHCTatCaAsync();
                var tHoSo = _banDo.LayAsync(_idHoSoBD);
                await Task.WhenAll(tLoai, tKho, tThoiHan, tPhamVi, tDvhc, tHoSo);

                HoSoBanDoSua hs = tHoSo.Result;
                if (hs == null)
                {
                    ThongBao.CanhBao("Không tìm thấy hồ sơ bản đồ (có thể đã bị xóa).", "Thông báo", this);
                    Close();
                    return;
                }

                GiaoDien.Nap(cboLoaiHS, tLoai.Result);
                GiaoDien.Nap(cboKho, tKho.Result);
                GiaoDien.Nap(cboThoiHan, tThoiHan.Result);
                GiaoDien.Nap(cboPhamVi, tPhamVi.Result);

                _dvhc.Nap(tDvhc.Result);
                GiaoDien.Nap(cboTinhCu, _dvhc.TinhCu);
                GiaoDien.Nap(cboTinh, _dvhc.TinhMoi);
                cboTinh.SelectedIndex = _dvhc.TinhMoi.Count == 1 ? 0 : -1;

                await HienThiHoSoAsync(hs);
                btnLuu.IsEnabled = true;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được dữ liệu hồ sơ bản đồ.", ex, this);
            }
            finally
            {
                _dangNap = false;
            }
        }

        private async Task HienThiHoSoAsync(HoSoBanDoSua hs)
        {
            txtMaHoSo.Text = hs.MaHoSo;
            txtTapBDSo.Text = hs.TapBDSo;
            txtTieuDeNoiDungBD.Text = hs.TieuDe;
            txtSoDia.Text = hs.SoDia;
            txtGhiChu.Text = hs.GhiChu;
            dpNgayTaiLieu.SelectedDate = hs.NgayTaiLieu;
            dpNgayDoVe.SelectedDate = hs.NgayDoVe;

            cboLoaiHS.SelectedValue = hs.IdLoaiHS;
            cboPhamVi.SelectedValue = hs.IdPhamViCC;
            cboThoiHan.SelectedValue = hs.IdThoiHan;

            HienThiDvhc(hs);
            await HienThiViTriLuuTruAsync(hs);
        }

        private void HienThiDvhc(HoSoBanDoSua hs)
        {
            DvhcCuItem huyen = null, xaCu = null;
            foreach (var h in _dvhc.HuyenCu(null))
            {
                xaCu = _dvhc.XaCu(h.MaHuyen).FirstOrDefault(x =>
                    string.Equals((x.Id ?? "").Trim(), (hs.IdDVHCCu ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (xaCu != null) { huyen = h; break; }
            }

            List<DvhcItem> dsDvhc = _dvhc.TatCaDvhc;

            if (huyen != null)
            {
                cboTinhCu.SelectedValue = huyen.IdTinh;
                GiaoDien.Nap(cboHuyenCu, _dvhc.HuyenCu(huyen.IdTinh));
                cboHuyenCu.SelectedItem = huyen;
                GiaoDien.Nap(cboDVHCCu, _dvhc.XaCu(huyen.MaHuyen));
                cboDVHCCu.SelectedItem = xaCu;

                var tuongUng = _dvhc.DvhcTuongUng(xaCu.Id);
                if (tuongUng.Any(d => d.Id == hs.IdDVHC)) dsDvhc = tuongUng;
            }
            else
            {
                GiaoDien.Nap(cboHuyenCu, _dvhc.HuyenCu(null));
                GiaoDien.Nap(cboDVHCCu, null);
            }

            GiaoDien.Nap(cboDVHC, dsDvhc);
            cboDVHC.SelectedValue = hs.IdDVHC;
        }

        private async Task HienThiViTriLuuTruAsync(HoSoBanDoSua hs)
        {
            GiaoDien.Nap(cboKe, null);
            GiaoDien.Nap(cboNgan, null);
            if (hs.IdKho == null) return;

            cboKho.SelectedValue = hs.IdKho.Value;
            GiaoDien.Nap(cboKe, await _danhMuc.KeAsync(hs.IdKho.Value));
            if (hs.IdKe == null) return;

            cboKe.SelectedValue = hs.IdKe.Value;
            GiaoDien.Nap(cboNgan, await _danhMuc.NganAsync(hs.IdKe.Value));
            if (hs.IdNgan != null) cboNgan.SelectedValue = hs.IdNgan.Value;
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Xã mới)

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            _dangNap = true;
            try
            {
                GiaoDien.Nap(cboHuyenCu, _dvhc.HuyenCu(cboTinhCu.SelectedValue as string));
                GiaoDien.Nap(cboDVHCCu, null);
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNap = false; }
        }

        private void CboHuyenCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            _dangNap = true;
            try
            {
                var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
                GiaoDien.Nap(cboDVHCCu, huyen == null ? null : _dvhc.XaCu(huyen.MaHuyen));
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNap = false; }
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || !_dvhc.DaNap) return;
            var xaCu = cboDVHCCu.SelectedItem as DvhcCuItem;

            _dangNap = true;
            try
            {
                if (xaCu == null)
                {
                    GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
                    return;
                }
                var ds = _dvhc.DvhcTuongUng(xaCu.Id);
                GiaoDien.Nap(cboDVHC, ds.Count == 0 ? _dvhc.TatCaDvhc : ds);
                if (ds.Count == 1) cboDVHC.SelectedIndex = 0;
            }
            finally { _dangNap = false; }
        }

        #endregion

        #region Vị trí lưu trữ: Kho -> Kệ -> Ngăn

        private async void CboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                int? id = cboKho.SelectedValue as int?;
                GiaoDien.Nap(cboKe, id.HasValue ? await _danhMuc.KeAsync(id.Value) : null);
                GiaoDien.Nap(cboNgan, null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách kệ.", ex, this); }
            finally { _dangNap = false; }
        }

        private async void CboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                int? id = cboKe.SelectedValue as int?;
                GiaoDien.Nap(cboNgan, id.HasValue ? await _danhMuc.NganAsync(id.Value) : null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách ngăn.", ex, this); }
            finally { _dangNap = false; }
        }

        #endregion

        #region Lưu dữ liệu & Đóng form

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            HoSoBanDoSua input = ThuThapDuLieu();
            if (input == null) return;

            btnLuu.IsEnabled = false;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await _banDo.CapNhatAsync(input);
                ThongBao.ThongTin("Đã cập nhật hồ sơ bản đồ " + input.MaHoSo + ".", "Thông báo", this);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi, chưa cập nhật được hồ sơ bản đồ.", ex, this);
            }
            finally
            {
                System.Windows.Input.Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
            }
        }

        private HoSoBanDoSua ThuThapDuLieu()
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

            return new HoSoBanDoSua
            {
                IdHoSoBD = _idHoSoBD,
                MaHoSo = txtMaHoSo.Text,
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
                GhiChu = txtGhiChu.Text.Trim()
            };
        }

        private void BtnHuy_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        #endregion
    }
}