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
    public partial class NhapHoSoDatDai : System.Windows.Controls.UserControl
    {
        #region Trường dữ liệu và thuộc tính

        public static readonly List<LoaiDatItem> DanhSachLoaiDat = new List<LoaiDatItem>
        {
            new LoaiDatItem { Ma = "ONT", Ten = "Đất ở tại nông thôn" },
            new LoaiDatItem { Ma = "ODT", Ten = "Đất ở tại đô thị" },
            new LoaiDatItem { Ma = "LUC", Ten = "Đất chuyên trồng lúa nước" },
            new LoaiDatItem { Ma = "LUK", Ten = "Đất trồng lúa nước còn lại" },
            new LoaiDatItem { Ma = "BHK", Ten = "Đất trồng cây hằng năm khác" },
            new LoaiDatItem { Ma = "CLN", Ten = "Đất trồng cây lâu năm" },
            new LoaiDatItem { Ma = "RSX", Ten = "Đất rừng sản xuất" },
            new LoaiDatItem { Ma = "NTS", Ten = "Đất nuôi trồng thủy sản" },
            new LoaiDatItem { Ma = "TMD", Ten = "Đất thương mại, dịch vụ" },
            new LoaiDatItem { Ma = "SKC", Ten = "Đất cơ sở sản xuất phi nông nghiệp" }
        };

        private readonly ObservableCollection<ThuaDatItem> _thuaDat = new ObservableCollection<ThuaDatItem>();
        private readonly List<LoaiDatChonItem> _dsLoaiDat = LoaiDatHelper.TaoDanhSachChon();
        private bool _dangCapNhatLoaiDat;
        private HoSoService _service;
        private bool _dangNap;
        private bool _daNap;

        private readonly DvhcBoLoc _dvhc = new DvhcBoLoc();

        public string TienTo { get; set; } = CauHinh.TienToMaHoSo;
        public int? IdUser { get; set; }
        public event EventHandler DongForm;

        #endregion

        #region Khởi tạo & Nạp danh mục

        public NhapHoSoDatDai()
        {
            InitializeComponent();

            cboTinhCu.SelectionChanged += CboTinhCu_SelectionChanged;

            dgThuaDat.ItemsSource = _thuaDat;

            CuonTrangMuot.Gan(this, dgThuaDat);
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtSoHoSo, nutLuu: btnLuu);
            _thuaDat.CollectionChanged += (s, e) => CapNhatTong();

            cboLoaiDat.ItemsSource = _dsLoaiDat;
            CapNhatHienThiLoaiDat();

            Loaded += async (s, e) =>
            {
                if (DesignerProperties.GetIsInDesignMode(this) || _daNap) return;
                _daNap = true;
                await NapDanhMucAsync();
            };
        }

        private async Task NapDanhMucAsync()
        {
            _dangNap = true;
            try
            {
                _service = new HoSoService(TienTo);

                var tNhom = _service.NhomHSAsync();
                var tLoai = _service.LoaiHSAsync(null);
                var tDvhc = _service.DVHCTatCaAsync();
                var tKho = _service.KhoAsync();
                var tThoiHan = _service.ThoiHanAsync();
                var tPhamVi = _service.PhamViCungCapAsync();
                var tTinhTrang = _service.TinhTrangHSAsync();
                await Task.WhenAll(tNhom, tLoai, tDvhc, tKho, tThoiHan, tPhamVi, tTinhTrang);

                var dsNhom = tNhom.Result;
                dsNhom.Insert(0, new DanhMucItem { Id = 0, Ten = "(Tất cả nhóm)" });
                GiaoDien.Nap(cboNhomHS, dsNhom);
                GiaoDien.Nap(cboLoaiHS, tLoai.Result);
                NapDVHC(tDvhc.Result);
                GiaoDien.Nap(cboKho, tKho.Result);
                GiaoDien.Nap(cboKe, null);
                GiaoDien.Nap(cboNgan, null);
                GiaoDien.Nap(cboHop, null);
                GiaoDien.Nap(cboThoiHan, tThoiHan.Result);
                GiaoDien.Nap(cboPhamVi, tPhamVi.Result);
                GiaoDien.Nap(cboTinhTrang, tTinhTrang.Result);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được danh mục từ CSDL.", ex);
            }
            finally
            {
                _dangNap = false;
            }
        }

        #endregion

        #region Đơn vị hành chính (Tỉnh cũ -> Huyện cũ -> Xã cũ ; Xã mới)

        private void NapDVHC(DvhcDuLieu dl)
        {
            _dvhc.Nap(dl);

            GiaoDien.Nap(cboTinhCu, _dvhc.TinhCu);
            cboTinhCu.SelectedIndex = -1;

            GiaoDien.Nap(cboTinh, _dvhc.TinhMoi);
            cboTinh.SelectedIndex = _dvhc.TinhMoi.Count == 1 ? 0 : -1;

            GiaoDien.Nap(cboHuyenCu, _dvhc.HuyenCu(null));
            GiaoDien.Nap(cboDVHCCu, null);
            GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);
        }

        private void CboTinhCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _service == null) return;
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
            if (_dangNap || _service == null) return;
            _dangNap = true;
            try
            {
                var huyen = cboHuyenCu.SelectedItem as DvhcCuItem;
                var xa = huyen == null ? new List<DvhcCuItem>() : _dvhc.XaCu(huyen.MaHuyen);
                GiaoDien.Nap(cboDVHCCu, xa);
                GiaoDien.Nap(cboDVHC, _dvhc.TatCaDvhc);

                if (huyen != null && xa.Count == 0)
                {
                    txtKetQua.Text = "Huyện \"" + huyen.Ten + "\" chưa có xã cũ nào trong danh mục.";
                }
                else
                {
                    txtKetQua.Text = "";
                }
            }
            finally { _dangNap = false; }
        }

        private void CboDVHCCu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _service == null) return;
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
            if (_dangNap || _service == null) return;
            _dangNap = true;
            try
            {
                int? id = cboNhomHS.SelectedValue as int?;
                if (id == 0) id = null;
                GiaoDien.Nap(cboLoaiHS, await _service.LoaiHSAsync(id));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được loại hồ sơ.", ex); }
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
            if (_dangNap || _service == null) return;
            _dangNap = true;
            try
            {
                int? id = cboKho.SelectedValue as int?;
                GiaoDien.Nap(cboKe, id == null ? null : await _service.KeAsync(id.Value));
                GiaoDien.Nap(cboNgan, null);
                GiaoDien.Nap(cboHop, null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách kệ.", ex); }
            finally { _dangNap = false; }
        }

        private async void CboKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _service == null) return;
            _dangNap = true;
            try
            {
                int? id = cboKe.SelectedValue as int?;
                GiaoDien.Nap(cboNgan, id == null ? null : await _service.NganAsync(id.Value));
                GiaoDien.Nap(cboHop, null);
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách ngăn.", ex); }
            finally { _dangNap = false; }
        }

        private async void CboNgan_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangNap || _service == null) return;
            _dangNap = true;
            try
            {
                int? id = cboNgan.SelectedValue as int?;
                GiaoDien.Nap(cboHop, id == null ? null : await _service.HopAsync(id.Value));
            }
            catch (Exception ex) { ThongBao.BaoLoi("Không tải được danh sách hộp.", ex); }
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
            for (int i = 0; i < _thuaDat.Count; i++)
            {
                _thuaDat[i].Stt = i + 1;
            }

            decimal tong = _thuaDat.Sum(t => t.DienTich ?? 0m);
            txtTongThua.Text = "Tổng số: " + _thuaDat.Count + " thửa";
            txtTongDienTich.Text = "Tổng diện tích: " + tong.ToString("N2", CauHinh.ViVN) + " m²";
        }

        #endregion

        #region Lưu hồ sơ

        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            if (_service == null)
            {
                ThongBao.CanhBao("Chưa kết nối được CSDL. Bấm \"Làm mới dữ liệu\" để thử lại.");
                return;
            }

            HoSoInput input = ThuThapDuLieu();
            if (input == null) return;

            btnLuu.IsEnabled = false;
            System.Windows.Input.Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                input.IdUser = IdUser ?? PhienDangNhap.IdUser;

                string ma = await _service.LuuAsync(input);

                ThongBao.ThongTin("Lưu hồ sơ thành công.\nMã hồ sơ: " + ma);

                await LamMoiAsync();
                txtKetQua.Text = "Mã hồ sơ vừa lưu: " + ma;
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi, chưa lưu được hồ sơ.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
            }
        }

        private HoSoInput ThuThapDuLieu()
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
            if (string.IsNullOrEmpty(idDVHCCu))
            {
                ThongBao.BaoThieu("Vui lòng chọn Xã/Phường cũ.", cboDVHCCu);
                return null;
            }
            if (string.IsNullOrEmpty(idDVHC))
            {
                ThongBao.BaoThieu("Vui lòng chọn Xã/Phường hiện tại.", cboDVHC);
                return null;
            }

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
            if (!NhapLieu.DocSoNguyenKhongAm(txtSLTrang, "Số lượng trang đi", out slTrang)) return null;

            var input = new HoSoInput
            {
                SoHoSo = soHoSo,
                TenHoSo = tenHoSo,
                TieuDe = NhapLieu.NullNeuRong(txtTrichYeu.Text),
                SoQDGiay = NhapLieu.NullNeuRong(txtSoQD.Text),
                IdLoaiHS = idLoai.Value,
                IdDVHCCu = idDVHCCu,
                IdDVHC = idDVHC,
                IdPhamViCC = idPhamVi.Value,
                IdTinhTrang = cboTinhTrang.SelectedValue as int?,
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

        #endregion

        #region Làm mới & Hủy

        private async Task LamMoiAsync()
        {
            txtSoHoSo.Clear();
            txtTenHoSo.Clear();
            txtSoQD.Clear();
            txtTrichYeu.Clear();
            txtSoTo.Clear();
            txtSoThua.Clear();
            txtDienTich.Clear();
            LoaiDatHelper.BoChonTatCa(_dsLoaiDat);
            CapNhatHienThiLoaiDat();
            cboLoaiDat.IsDropDownOpen = false;
            _thuaDat.Clear();
            txtSLVB.Clear();
            txtSLTo.Clear();
            txtSLTrang.Clear();
            dpNgayBatDau.SelectedDate = null;
            dpNgayKetThuc.SelectedDate = null;
            txtGhiChu.Clear();
            txtKetQua.Text = "";

            await NapDanhMucAsync();
            txtSoHoSo.Focus();
        }

        private async void BtnLamMoi_Click(object sender, RoutedEventArgs e)
        {
            await LamMoiAsync();
        }

        private async void BtnHuy_Click(object sender, RoutedEventArgs e)
        {
            var h = DongForm;
            if (h != null) h(this, EventArgs.Empty);
            else await LamMoiAsync();
        }

        #endregion

        #region Tiện ích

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