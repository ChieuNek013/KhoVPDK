using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UI
{

    public partial class ChinhSuaHSDatDai : Window
    {
        #region Trường dữ liệu

        private readonly long _idHoSo;
        private readonly HoSoService _service = new HoSoService();
        private readonly DvhcBoLoc _dvhc = new DvhcBoLoc();
        private readonly ObservableCollection<ThuaDatItem> _thuaDat = new ObservableCollection<ThuaDatItem>();
        private readonly List<LoaiDatChonItem> _dsLoaiDat = LoaiDatHelper.TaoDanhSachChon();
        private bool _dangCapNhatLoaiDat;
        private bool _dangNap;
        private bool _daNap;
        private HoSoSua _hoSo;

        #endregion

        #region Khởi tạo & Nạp dữ liệu

        public ChinhSuaHSDatDai(long idHoSo)
        {
            InitializeComponent();
            _idHoSo = idHoSo;

            dgThuaDat.ItemsSource = _thuaDat;
            dgThuaDat.PreviewMouseWheel += DgThuaDat_PreviewMouseWheel;
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtSoHoSo, nutLuu: btnLuu);
            _thuaDat.CollectionChanged += (s, e) => CapNhatTong();

            cboLoaiDat.ItemsSource = _dsLoaiDat;
            CapNhatHienThiLoaiDat();

            btnLuu.IsEnabled = false;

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
                var tNhom = _service.NhomHSAsync();
                var tLoai = _service.LoaiHSAsync(null);
                var tDvhc = _service.DVHCTatCaAsync();
                var tKho = _service.KhoAsync();
                var tThoiHan = _service.ThoiHanAsync();
                var tPhamVi = _service.PhamViCungCapAsync();
                var tHoSo = _service.LayAsync(_idHoSo);
                await Task.WhenAll(tNhom, tLoai, tDvhc, tKho, tThoiHan, tPhamVi, tHoSo);

                HoSoSua hs = tHoSo.Result;
                if (hs == null)
                {
                    ThongBao.CanhBao("Không tìm thấy hồ sơ (có thể đã bị xóa).", "Thông báo", this);
                    Close();
                    return;
                }

                var dsNhom = tNhom.Result;

                GiaoDien.Nap(cboNhomHS, dsNhom);
                GiaoDien.Nap(cboLoaiHS, tLoai.Result);
                GiaoDien.Nap(cboKho, tKho.Result);
                GiaoDien.Nap(cboThoiHan, tThoiHan.Result);
                GiaoDien.Nap(cboPhamVi, tPhamVi.Result);

                _dvhc.Nap(tDvhc.Result);
                GiaoDien.Nap(cboTinhCu, _dvhc.TinhCu);
                GiaoDien.Nap(cboTinh, _dvhc.TinhMoi);
                cboTinh.SelectedIndex = _dvhc.TinhMoi.Count == 1 ? 0 : -1;

                _hoSo = hs;
                await HienThiHoSoAsync(hs);
                btnLuu.IsEnabled = true;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được dữ liệu hồ sơ.", ex, this);
            }
            finally
            {
                _dangNap = false;
            }
        }

        private async Task HienThiHoSoAsync(HoSoSua hs)
        {
            txtMaHoSo.Text = hs.MaHoSo;
            txtSoHoSo.Text = hs.SoHoSo;
            txtTenHoSo.Text = hs.TenHoSo;
            txtSoQD.Text = hs.SoQDGiay;
            txtGhiChu.Text = hs.GhiChu;
            txtSLVB.Text = (hs.SoLuongVB ?? hs.SoLuongVBTuTinh ?? 0).ToString();
            txtSLTo.Text = hs.SoLuongTo.HasValue ? hs.SoLuongTo.Value.ToString() : "";
            txtSLTrang.Text = (hs.SoLuongTrang ?? hs.SoLuongTrangTuTinh ?? 0).ToString();

            dpNgayBatDau.SelectedDate = hs.NgayBatDau;
            dpNgayKetThuc.SelectedDate = hs.NgayKetThuc;

            cboLoaiHS.SelectedValue = hs.IdLoaiHS;
            var loai = cboLoaiHS.SelectedItem as DanhMucItem;
            if (loai != null && loai.IdCha != null) cboNhomHS.SelectedValue = loai.IdCha.Value;

            cboThoiHan.SelectedValue = hs.IdThoiHan;
            cboPhamVi.SelectedValue = hs.IdPhamViCC;

            HienThiDvhc(hs);
            await HienThiViTriLuuTruAsync(hs);

            _thuaDat.Clear();
            foreach (var t in hs.ThuaDat)
            {
                t.LoaiDat = LoaiDatHelper.ChuanHoaMa(t.LoaiDat);
                t.LoaiDatHienThi = LoaiDatHelper.DinhDangHienThi(t.LoaiDat);
                _thuaDat.Add(t);
            }
        }

        private void HienThiDvhc(HoSoSua hs)
        {
            DvhcCuItem huyen = null, xaCu = null;
            foreach (var h in _dvhc.HuyenCu(null))
            {
                xaCu = _dvhc.XaCu(h.MaHuyen).FirstOrDefault(x => string.Equals((x.Id ?? "").Trim(), (hs.IdDVHCCu ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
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

        private async Task HienThiViTriLuuTruAsync(HoSoSua hs)
        {
            GiaoDien.Nap(cboKe, null);
            GiaoDien.Nap(cboNgan, null);
            GiaoDien.Nap(cboHop, null);
            if (hs.IdKho == null) return;

            cboKho.SelectedValue = hs.IdKho.Value;
            GiaoDien.Nap(cboKe, await _service.KeAsync(hs.IdKho.Value));
            if (hs.IdKe == null) return;

            cboKe.SelectedValue = hs.IdKe.Value;
            GiaoDien.Nap(cboNgan, await _service.NganAsync(hs.IdKe.Value));
            if (hs.IdNgan == null) return;

            cboNgan.SelectedValue = hs.IdNgan.Value;
            GiaoDien.Nap(cboHop, await _service.HopAsync(hs.IdNgan.Value));
            if (hs.IdHop != null) cboHop.SelectedValue = hs.IdHop.Value;
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Xã mới)

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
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
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
                GiaoDien.Nap(cboDVHCCu, huyen == null ? new List<DvhcCuItem>() : _dvhc.XaCu(huyen.MaHuyen));
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
            }
            finally { _dangNap = false; }
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            var xaCu = cboDVHCCu.SelectedItem as DvhcCuItem;
            if (xaCu == null) return;

            _dangNap = true;
            try
            {
                var ds = _dvhc.DvhcTuongUng(xaCu.Id);
                if (ds.Count == 0)
                {
                    GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
                }
                else
                {
                    GiaoDien.Nap(cboDVHC, ds);
                    if (ds.Count == 1) cboDVHC.SelectedIndex = 0;
                }
            }
            finally { _dangNap = false; }
        }

        #endregion

        #region Nhóm hồ sơ <-> Loại hồ sơ

        private async void CboNhomHS_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                int? id = cboNhomHS.SelectedValue as int?;
                if (id == 0) id = null;
                GiaoDien.Nap(cboLoaiHS, await _service.LoaiHSAsync(id));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được loại hồ sơ.", ex, this); }
            finally { _dangNap = false; }
        }

        private void CboLoaiHS_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            var loai = cboLoaiHS.SelectedItem as DanhMucItem;
            if (loai == null || loai.IdCha == null) return;
            if ((cboNhomHS.SelectedValue as int?) == loai.IdCha) return;

            _dangNap = true;
            try { cboNhomHS.SelectedValue = loai.IdCha.Value; }
            finally { _dangNap = false; }
        }

        #endregion

        #region Vị trí lưu trữ: Kho -> Kệ -> Ngăn -> Hộp

        private async void CboKho_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                int? id = cboKho.SelectedValue as int?;
                GiaoDien.Nap(cboKe, id == null ? null : await _service.KeAsync(id.Value));
                GiaoDien.Nap(cboNgan, null);
                GiaoDien.Nap(cboHop, null);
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
                GiaoDien.Nap(cboNgan, id == null ? null : await _service.NganAsync(id.Value));
                GiaoDien.Nap(cboHop, null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách ngăn.", ex, this); }
            finally { _dangNap = false; }
        }

        private async void CboNgan_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap) return;
            _dangNap = true;
            try
            {
                int? id = cboNgan.SelectedValue as int?;
                GiaoDien.Nap(cboHop, id == null ? null : await _service.HopAsync(id.Value));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách hộp.", ex, this); }
            finally { _dangNap = false; }
        }

        #endregion

        #region Danh sách thửa đất

        private void BtnThemThua_Click(object sender, RoutedEventArgs e)
        {
            int soTo, soThua;
            if (!NhapLieu.DocSoNguyenDuong(txtSoTo, "Số tờ", out soTo)) return;
            if (!NhapLieu.DocSoNguyenDuong(txtSoThua, "Số thửa", out soThua)) return;

            decimal? dienTich;
            if (!NhapLieu.DocDienTich(txtDienTich, out dienTich)) return;

            string maLoai = LoaiDatHelper.GhepMaDaChon(_dsLoaiDat);
            string maChuan = maLoai ?? string.Empty;

            if (_thuaDat.Any(t => t.SoTo == soTo && t.SoThua == soThua && string.Equals(LoaiDatHelper.ChuanHoaMa(t.LoaiDat), maChuan, StringComparison.OrdinalIgnoreCase)))
            {
                ThongBao.BaoThieu("Thửa đất này (cùng tờ, thửa và loại đất) đã có trong danh sách. Nếu cùng thửa nhưng khác loại đất, vui lòng chọn loại đất khác.", txtSoThua);
                return;
            }

            _thuaDat.Add(new ThuaDatItem
            {
                SoTo = soTo,
                SoThua = soThua,
                DienTich = dienTich,
                LoaiDat = maLoai,
                LoaiDatHienThi = LoaiDatHelper.DinhDangHienThi(maLoai)
            });

            txtSoThua.Clear();
            txtDienTich.Clear();
            txtSoThua.Focus();
        }

        private void CapNhatHienThiLoaiDat()
        {
            _dangCapNhatLoaiDat = true;
            try
            {
                cboLoaiDat.SelectedIndex = -1;
                cboLoaiDat.Text = LoaiDatHelper.DinhDangHienThiOChon(_dsLoaiDat);
                cboLoaiDat.ToolTip = LoaiDatHelper.DinhDangGhiChuDayDu(_dsLoaiDat);
            }
            finally
            {
                _dangCapNhatLoaiDat = false;
            }
        }

        private void ChkLoaiDat_Click(object sender, RoutedEventArgs e)
        {
            CapNhatHienThiLoaiDat();
        }

        private void CboLoaiDat_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            LoaiDatHelper.XuLyNhanMoDanhSach(cboLoaiDat, e);
        }

        private void CboLoaiDat_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangCapNhatLoaiDat) return;
            if (cboLoaiDat.SelectedItem is LoaiDatChonItem item)
            {
                item.IsSelected = !item.IsSelected;
            }
            Dispatcher.BeginInvoke(new Action(CapNhatHienThiLoaiDat));
        }

        private void CboLoaiDat_DropDownClosed(object sender, EventArgs e)
        {
            CapNhatHienThiLoaiDat();
        }

        private void XoaThua_Click(object sender, RoutedEventArgs e)
        {
            var item = ((FrameworkElement)sender).DataContext as ThuaDatItem;
            if (item != null) _thuaDat.Remove(item);
        }

        private void CapNhatTong()
        {
            decimal tong = _thuaDat.Sum(t => t.DienTich ?? 0m);
            txtTongThua.Text = "Tổng số: " + _thuaDat.Count + " thửa";
            txtTongDienTich.Text = "Tổng diện tích: " + tong.ToString("N2", CauHinh.ViVN) + " m²";
        }

        #endregion

        #region Lưu dữ liệu & Đóng form

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            HoSoSua input = ThuThapDuLieu();
            if (input == null) return;

            btnLuu.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await _service.CapNhatAsync(input);
                ThongBao.ThongTin("Đã cập nhật hồ sơ " + input.MaHoSo + ".", "Thông báo", this);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi, chưa cập nhật được hồ sơ.", ex, this);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
            }
        }

        private HoSoSua ThuThapDuLieu()
        {
            string soHoSo = txtSoHoSo.Text.Trim();
            string tenHoSo = txtTenHoSo.Text.Trim();

            if (soHoSo.Length == 0) { ThongBao.BaoThieu("Vui lòng nhập Số hồ sơ.", txtSoHoSo); return null; }
            if (tenHoSo.Length == 0) { ThongBao.BaoThieu("Vui lòng nhập Tên hồ sơ.", txtTenHoSo); return null; }
            if (tenHoSo.Length > CauHinh.DoDaiToiDaTenHoSo)
            {
                ThongBao.BaoThieu("Tên hồ sơ tối đa " + CauHinh.DoDaiToiDaTenHoSo + " ký tự.", txtTenHoSo);
                return null;
            }

            int? idLoai = cboLoaiHS.SelectedValue as int?;
            if (idLoai == null) { ThongBao.BaoThieu("Vui lòng chọn Loại hồ sơ.", cboLoaiHS); return null; }

            string idDVHCCu = cboDVHCCu.SelectedValue as string;
            string idDVHC = cboDVHC.SelectedValue as string;
            if (string.IsNullOrEmpty(idDVHCCu)) { ThongBao.BaoThieu("Vui lòng chọn Xã/Phường cũ.", cboDVHCCu); return null; }
            if (string.IsNullOrEmpty(idDVHC)) { ThongBao.BaoThieu("Vui lòng chọn Xã/Phường hiện tại.", cboDVHC); return null; }

            int? idPhamVi = cboPhamVi.SelectedValue as int?;
            if (idPhamVi == null) { ThongBao.BaoThieu("Vui lòng chọn Phạm vi cung cấp.", cboPhamVi); return null; }

            int? idThoiHan = cboThoiHan.SelectedValue as int?;
            if (idThoiHan == null) { ThongBao.BaoThieu("Vui lòng chọn Thời hạn bảo quản.", cboThoiHan); return null; }

            DateTime? bd = dpNgayBatDau.SelectedDate;
            DateTime? kt = dpNgayKetThuc.SelectedDate;
            if (bd.HasValue && kt.HasValue && kt.Value < bd.Value)
            {
                ThongBao.BaoThieu("Ngày kết thúc không được trước ngày bắt đầu.", dpNgayKetThuc);
                return null;
            }

            int? slVB, slTo, slTrang;
            if (!NhapLieu.DocSoNguyenKhongAm(txtSLVB, "Số lượng văn bản", out slVB)) return null;
            if (!NhapLieu.DocSoNguyenKhongAm(txtSLTo, "Số lượng tờ", out slTo)) return null;
            if (!NhapLieu.DocSoNguyenKhongAm(txtSLTrang, "Số lượng trang", out slTrang)) return null;

            if (_hoSo.SoLuongVB == null && slVB == (_hoSo.SoLuongVBTuTinh ?? 0)) slVB = null;
            if (_hoSo.SoLuongTrang == null && slTrang == (_hoSo.SoLuongTrangTuTinh ?? 0)) slTrang = null;

            var input = new HoSoSua
            {
                IdHoSo = _idHoSo,
                MaHoSo = txtMaHoSo.Text,
                SoHoSo = soHoSo,
                TenHoSo = tenHoSo,
                SoQDGiay = NhapLieu.NullNeuRong(txtSoQD.Text),
                IdLoaiHS = idLoai.Value,
                IdDVHCCu = idDVHCCu,
                IdDVHC = idDVHC,
                IdPhamViCC = idPhamVi.Value,
                IdThoiHan = idThoiHan.Value,
                IdHop = cboHop.SelectedValue as int?,
                NgayBatDau = bd,
                NgayKetThuc = kt,
                SoLuongVB = slVB,
                SoLuongTo = slTo,
                SoLuongTrang = slTrang,
                GhiChu = NhapLieu.NullNeuRong(txtGhiChu.Text)
            };
            input.ThuaDat.AddRange(_thuaDat);
            return input;
        }

        private void BtnHuy_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        #endregion

        #region Tiện ích

        private void DgThuaDat_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            svChinh.ScrollToVerticalOffset(svChinh.VerticalOffset - e.Delta);
        }

        private void SoNguyen_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            NhapLieu.ChiNhapSo(sender, e);
        }

        private void SoThuc_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            NhapLieu.ChiNhapSoThuc(sender, e);
        }

        #endregion
    }
}
