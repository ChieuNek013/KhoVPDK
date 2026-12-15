using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace UI
{

    public partial class NhapToBanDo : System.Windows.Controls.UserControl
    {
        public HoSoBanDoService Service { get; set; } = new HoSoBanDoService();
        public int IdHoSoBD { get; set; }
        public int? IdUser { get; set; }

        public ToBanDoRow RowSua { get; set; }

        public bool DaThayDoi { get; private set; }

        public event EventHandler DongYeuCau;

        private readonly HoSoFileService _fileService = new HoSoFileService();
        private int? _idToDangSua;
        private ToBanDoRow _rowDangSua;
        private string _duongDanDgnChon;
        private bool _goDgnKhiLuu;
        private bool _dangDatLai;
        private bool _dangXuLyFile;

        public sealed class DongHienThi
        {
            public ToBanDoRow Goc { get; set; }
            public int Id { get { return Goc.Id; } }
            public string ToSo { get { return Convert.ToString(Goc.ToSo); } }
            public int TongThua { get { return Goc.TongThua; } }
            public string TyLeHienThi { get { return Convert.ToString(Goc.TyLe); } }
            public string TinhTrangHienThi { get { return Convert.ToString(Goc.TinhTrang); } }
            public object NgayDoVe { get { return Goc.NgayDoVe; } }
            public object NgayCapNhat { get { return null; } }
            public string GhiChu { get { return Goc.GhiChu; } }
            public bool CoFile { get { return Goc.CoFile; } }
            public string TenFileHienThi { get { return Goc.CoFile ? Goc.TenFileHienThi : "Chưa có file"; } }
            public string FileLocation { get { return Goc.FileLocation; } }
        }

        public NhapToBanDo()
        {
            InitializeComponent();
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, oDauTien: txtToSo, nutLuu: btnThemTo, boQuaDataGrid: true);

            txtToSo.PreviewTextInput += NhapLieu.ChiNhapSo;
            txtTongThua.PreviewTextInput += NhapLieu.ChiNhapSo;

            txtToSo.KeyDown += NhapKeyDown;
            txtTongThua.KeyDown += NhapKeyDown;
            txtGhiChuChiTiet.KeyDown += NhapKeyDown;
            cboTyLe.KeyDown += NhapKeyDown;
            cboTinhTrang.KeyDown += NhapKeyDown;
            dpNgayDoVeChiTiet.KeyDown += NhapKeyDown;

            btnThemTo.Click += BtnThemTo_Click;
            dgChiTietBD.SelectionChanged += DgChiTietBD_SelectionChanged;

            Loaded += NhapToBanDo_Loaded;
        }

        #region Nạp dữ liệu

        private async void NhapToBanDo_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= NhapToBanDo_Loaded;
            try
            {
                var tTyLe = Service.TyLeAsync();
                var tTinhTrang = Service.TinhTrangAsync();
                await Task.WhenAll(tTyLe, tTinhTrang);
                GiaoDien.Nap(cboTyLe, tTyLe.Result);
                GiaoDien.Nap(cboTinhTrang, tTinhTrang.Result);

                await TaiDanhSachAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được dữ liệu tờ bản đồ.", ex);
                return;
            }

            if (RowSua != null)
            {
                var dong = dgChiTietBD.Items.OfType<DongHienThi>().FirstOrDefault(d => d.Id == RowSua.Id);
                if (dong != null)
                {
                    dgChiTietBD.SelectedItem = dong;
                    dgChiTietBD.ScrollIntoView(dong);
                }
            }
            else txtToSo.Focus();
        }

        private async Task TaiDanhSachAsync()
        {
            DanhMucBanDoDuLieu kq = await Service.DanhMucAsync(IdHoSoBD);
            dgChiTietBD.ItemsSource = kq.DanhSach.Select(r => new DongHienThi { Goc = r }).ToList();
            HienTongHop(kq.TongHop);
        }

        private void HienTongHop(ToBanDoTongHop t)
        {
            txtTongSoThua.Text = "Tổng số thửa: " + So(t.TongThua);
            txtTongToBanDo.Text = So(t.TongTo);
            txtTongTyLe500.Text = So(t.TyLe500);
            txtTongTyLe1000.Text = So(t.TyLe1000);
            txtTongTyLe2000.Text = So(t.TyLe2000);
            txtTongTyLe5000.Text = So(t.TyLe5000);
            txtTongTyLe10000.Text = So(t.TyLe10000);
        }

        private static string So(int n)
        {
            return n.ToString("N0", CauHinh.ViVN);
        }

        #endregion

        #region Thêm / sửa / xóa

        private void NhapKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            BtnThemTo_Click(sender, e);
        }

        private void DgChiTietBD_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_dangDatLai) return;
            var dong = dgChiTietBD.SelectedItem as DongHienThi;
            if (dong != null) BatDauSua(dong.Goc);
            else if (_idToDangSua.HasValue) BatDauThem(true);
        }

        private void BatDauThem(bool giuGiaTri)
        {
            _idToDangSua = null;
            _rowDangSua = null;
            _duongDanDgnChon = null;
            _goDgnKhiLuu = false;
            btnThemTo.Content = "+ Thêm";

            txtToSo.Clear();
            txtTongThua.Clear();
            txtGhiChuChiTiet.Clear();
            if (!giuGiaTri)
            {
                cboTyLe.SelectedIndex = -1;
                dpNgayDoVeChiTiet.SelectedDate = null;
                cboTinhTrang.SelectedIndex = -1;
            }
            CapNhatHienThiFileForm();

            _dangDatLai = true;
            dgChiTietBD.SelectedItem = null;
            _dangDatLai = false;

            txtToSo.Focus();
        }

        private void BatDauSua(ToBanDoRow row)
        {
            _idToDangSua = row.Id;
            _rowDangSua = row;
            _duongDanDgnChon = null;
            _goDgnKhiLuu = false;
            btnThemTo.Content = "Cập nhật";

            txtToSo.Text = row.ToSo;
            txtTongThua.Text = row.TongThua.ToString();
            cboTyLe.SelectedValue = row.IdTyLe;
            dpNgayDoVeChiTiet.SelectedDate = row.NgayDoVe;
            cboTinhTrang.SelectedValue = row.IdTinhTrang;
            txtGhiChuChiTiet.Text = row.GhiChu ?? "";
            CapNhatHienThiFileForm();

            txtToSo.Focus();
        }

        private void CapNhatHienThiFileForm()
        {
            if (!string.IsNullOrWhiteSpace(_duongDanDgnChon))
            {
                bdFileCard.Tag = "DaChon";
                txtFileDgn.Text = Path.GetFileName(_duongDanDgnChon);
                txtFileDgnPhu.Text = "File mới sẽ được tải lên khi bấm " + (_idToDangSua.HasValue ? "Cập nhật" : "+ Thêm");
            }
            else if (_rowDangSua != null && _rowDangSua.CoFile && !_goDgnKhiLuu)
            {
                bdFileCard.Tag = "DaCoFile";
                txtFileDgn.Text = _rowDangSua.TenFileHienThi;
                txtFileDgnPhu.Text = "File DGN đang đính kèm — bấm Xem DGN để mở hoặc Đổi DGN... để thay thế";
            }
            else if (_goDgnKhiLuu)
            {
                bdFileCard.Tag = "SeGo";
                txtFileDgn.Text = "Sẽ gỡ file DGN khi bấm Cập nhật";
                txtFileDgnPhu.Text = "Bấm Hoàn tác nếu bạn muốn giữ lại file đang đính kèm";
            }
            else
            {
                bdFileCard.Tag = "Trong";
                txtFileDgn.Text = "Chưa chọn file DGN";
                txtFileDgnPhu.Text = "Kéo thả file .dgn vào thẻ này hoặc bấm Chọn DGN";
            }
        }

        private void GanFileDgnMoi(string duongDan)
        {
            try
            {
                HoSoFileService.KiemTraDgn(duongDan);
                _duongDanDgnChon = duongDan;
                _goDgnKhiLuu = false;
                CapNhatHienThiFileForm();
            }
            catch (Exception ex)
            {
                ThongBao.CanhBao(ex.Message, "File DGN không hợp lệ");
            }
        }

        private void BdFileCard_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                e.Effects = System.Windows.DragDropEffects.Copy;
            else
                e.Effects = System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        private void BdFileCard_Drop(object sender, System.Windows.DragEventArgs e)
        {
            e.Handled = true;
            if (!e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)) return;
            var files = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            GanFileDgnMoi(files[0]);
        }

        private void BtnChonFileDgn_Click(object sender, RoutedEventArgs e)
        {
            string duongDan = HoSoFileService.ChonTepDgn();
            if (string.IsNullOrWhiteSpace(duongDan)) return;
            GanFileDgnMoi(duongDan);
        }

        private void BtnMoFileDgnForm_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_duongDanDgnChon))
                HoSoFileService.MoAnToan(null, _duongDanDgnChon);
            else if (_rowDangSua != null && _rowDangSua.CoFile)
                HoSoFileService.MoAnToan(_rowDangSua.FileLocation);
        }

        private void BtnGoFileDgnForm_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_duongDanDgnChon))
            {
                _duongDanDgnChon = null;
            }
            else if (_goDgnKhiLuu)
            {
                _goDgnKhiLuu = false;
            }
            else if (_rowDangSua != null && _rowDangSua.CoFile)
            {
                _goDgnKhiLuu = true;
            }
            CapNhatHienThiFileForm();
        }

        private ToBanDoItem DocForm()
        {
            int toSo;
            if (!NhapLieu.DocSoNguyenDuong(txtToSo, "Tờ số", out toSo)) return null;

            int? tongThua;
            if (!NhapLieu.DocSoNguyenKhongAm(txtTongThua, "Tổng thửa", out tongThua)) return null;
            if (!tongThua.HasValue)
            {
                ThongBao.BaoThieu("Vui lòng nhập Tổng thửa.", txtTongThua);
                return null;
            }

            int? tyLe = NhapLieu.SoNguyenHoacNull(cboTyLe.SelectedValue);
            if (!tyLe.HasValue)
            {
                ThongBao.BaoThieu("Vui lòng chọn Tỷ lệ.", cboTyLe);
                return null;
            }

            DateTime? ngayDoVe = dpNgayDoVeChiTiet.SelectedDate;
            if (!ngayDoVe.HasValue)
            {
                ThongBao.BaoThieu("Vui lòng chọn Ngày đo vẽ.", dpNgayDoVeChiTiet);
                return null;
            }

            int? tinhTrang = NhapLieu.SoNguyenHoacNull(cboTinhTrang.SelectedValue);
            if (!tinhTrang.HasValue)
            {
                ThongBao.BaoThieu("Vui lòng chọn Tình trạng.", cboTinhTrang);
                return null;
            }

            return new ToBanDoItem
            {
                ToSo = toSo,
                TongThua = tongThua.Value,
                IdTyLe = tyLe.Value,
                IdTinhTrang = tinhTrang,
                NgayDoVe = ngayDoVe,
                NgayCapNhat = DateTime.Now,
                GhiChu = NhapLieu.NullNeuRong(txtGhiChuChiTiet.Text)
            };
        }

        private async void BtnThemTo_Click(object sender, EventArgs e)
        {
            if (Service == null || IdHoSoBD <= 0)
            {
                ThongBao.CanhBao("Chưa mở hồ sơ bản đồ nào.");
                return;
            }

            ToBanDoItem item = DocForm();
            if (item == null) return;

            btnThemTo.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                bool themMoi = !_idToDangSua.HasValue;
                int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
                if (themMoi)
                {
                    await Service.ThemToKemFileAsync(IdHoSoBD, item, _duongDanDgnChon, idUserThaoTac);
                }
                else
                {
                    int? idFileCanGo = string.IsNullOrWhiteSpace(_duongDanDgnChon) && _goDgnKhiLuu && _rowDangSua != null
                        ? _rowDangSua.IdFile
                        : null;
                    await Service.CapNhatToKemFileAsync(_idToDangSua.Value, IdHoSoBD, item, _duongDanDgnChon, idFileCanGo, idUserThaoTac);
                }

                DaThayDoi = true;
                await TaiDanhSachAsync();

                BatDauThem(true);
                if (!themMoi && DongYeuCau != null && RowSua != null) DongYeuCau(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không lưu được tờ bản đồ.", ex);
            }
            finally
            {
                btnThemTo.IsEnabled = true;
                Mouse.OverrideCursor = null;
            }
        }

        private void BtnXemFileDgn_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null || !dong.CoFile) return;
            HoSoFileService.MoAnToan(dong.FileLocation);
        }

        private async void BtnGanHoacDoiFileDgn_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (_dangXuLyFile) return;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null || dong.Id <= 0) return;

            if (dong.CoFile && !ThongBao.XacNhan(
                "Tờ số " + dong.ToSo + " đã có file \"" + dong.TenFileHienThi + "\".\nBạn có muốn chọn file DGN mới để thay thế không?",
                "Thay file DGN"))
            {
                return;
            }

            string duongDan = HoSoFileService.ChonTepDgn();
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            _dangXuLyFile = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                FileDinhKem file = await _fileService.ThemDgnAsync(dong.Id, IdHoSoBD, duongDan, IdUser ?? PhienDangNhap.IdUser);
                dong.Goc.CapNhatFileDinhKem(file);
                DaThayDoi = true;
                dgChiTietBD.Items.Refresh();
                if (_idToDangSua == dong.Id) CapNhatHienThiFileForm();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đính kèm được file DGN.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLyFile = false;
            }
        }

        private async void BtnGoFileDgnDong_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (_dangXuLyFile) return;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null || !dong.Goc.IdFile.HasValue) return;

            if (!ThongBao.XacNhan("Gỡ file DGN \"" + dong.TenFileHienThi + "\" khỏi tờ số " + dong.ToSo + "?", "Xác nhận gỡ file"))
                return;

            _dangXuLyFile = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                await _fileService.XoaFileBanDoAsync(dong.Goc.IdFile.Value, IdUser ?? PhienDangNhap.IdUser);
                dong.Goc.CapNhatFileDinhKem(null);
                DaThayDoi = true;
                dgChiTietBD.Items.Refresh();
                if (_idToDangSua == dong.Id) CapNhatHienThiFileForm();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không gỡ được file DGN.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLyFile = false;
            }
        }

        private async void BtnXoaTo_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null) return;

            if (!ThongBao.XacNhan("Xóa tờ số " + dong.ToSo + " khỏi danh mục?", "Xác nhận xóa")) return;

            try
            {
                await Service.XoaToAsync(dong.Id);
                DaThayDoi = true;
                await TaiDanhSachAsync();
                if (_idToDangSua == dong.Id) BatDauThem(true);
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không xóa được tờ bản đồ.", ex);
            }
        }

        #endregion
    }
}