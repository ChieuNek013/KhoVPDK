using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using Cursors = System.Windows.Input.Cursors;
using ComboBox = System.Windows.Controls.ComboBox;
using UserControl = System.Windows.Controls.UserControl;

namespace UI
{

    public partial class NhapVanBanHoSo : UserControl
    {
        #region Khai_bao_Bien
        private ObservableCollection<HoSoChiTietItem> _ds = new ObservableCollection<HoSoChiTietItem>();
        private readonly HoSoFileService _fileService = new HoSoFileService();
        private HoSoChiTietService? _service;
        private CancellationTokenSource? _loadCts;
        private HoSoChiTietItem? _dangSua;
        private string? _duongDanPdfChon;
        private AutoSign.KetQuaDemTrangMotFile? _ketQuaDem;
        private bool _goPdfKhiLuu;
        private bool _dangXuLy;
        private bool _boQuaSelectionChanged;
        private bool _daNap;

        public int IdHoSo { get; set; }
        public int? IdUser { get; set; }
        public int? IdChiTietCanSua { get; set; }
        public bool HasChanges { get; private set; }

        public event EventHandler DongYeuCau;
        #endregion

        #region Khoi_tao
        public NhapVanBanHoSo()
        {
            InitializeComponent();

            dgChiTiet.ItemsSource = _ds;
            _ds.CollectionChanged += (s, e) => CapNhatTong();

            cboLoaiBan.ItemsSource = new List<string>(HoSoChiTietService.LoaiBanTen);

            CuonTrangMuot.Gan(this, dgChiTiet);
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtSoKyHieu, nutLuu: btnLuu);

            Loaded += async (s, e) =>
            {
                if (DesignerProperties.GetIsInDesignMode(this) || _daNap) return;
                _daNap = true;
                await NapDuLieuAsync();
            };

            Unloaded += (_, _) =>
            {
                var truoc = _loadCts;
                _loadCts = null;
                if (truoc != null)
                {
                    try { truoc.Cancel(); } catch { }
                }
            };
        }

        public NhapVanBanHoSo(int idHoSo, int? idUser = null) : this()
        {
            IdHoSo = idHoSo;
            IdUser = idUser;
        }
        #endregion

        #region Xu_ly_Du_lieu
        private async Task NapDuLieuAsync()
        {
            if (IdHoSo <= 0)
            {
                ThongBao.CanhBao("Chưa chỉ định hồ sơ cần nhập chi tiết.");
                YeuCauDong();
                return;
            }

            var truoc = _loadCts;
            using var cts = new CancellationTokenSource();
            _loadCts = cts;
            if (truoc != null)
            {
                try { truoc.Cancel(); } catch { }
            }
            CancellationToken ct = cts.Token;

            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                _service = new HoSoChiTietService();

                var tHoSo = _service.ThongTinHoSoAsync(IdHoSo, ct);
                var tDs = _service.DanhSachAsync(IdHoSo, ct);
                var tTinhTrang = TaiTinhTrangAnToanAsync(ct);
                await Task.WhenAll(tHoSo, tDs, tTinhTrang);
                if (ct.IsCancellationRequested) return;

                var hs = tHoSo.Result;
                if (hs == null)
                {
                    ThongBao.CanhBao("Không tìm thấy hồ sơ có ID = " + IdHoSo + ".");
                    YeuCauDong();
                    return;
                }

                txtThongTinHoSo.Text = "Mã hồ sơ: " + hs.MaHoSo + "   |   Số hồ sơ: " + hs.SoHoSo + "   |   Tên hồ sơ: " + hs.TenHoSo;
                cboTinhTrang.ItemsSource = tTinhTrang.Result;

                _ds = new ObservableCollection<HoSoChiTietItem>(tDs.Result);
                _ds.CollectionChanged += (s, e) => CapNhatTong();
                dgChiTiet.ItemsSource = _ds;
                CapNhatTong();

                if (IdChiTietCanSua.HasValue)
                {
                    var can = _ds.FirstOrDefault(i => i.Id == IdChiTietCanSua.Value);
                    if (can != null)
                    {
                        dgChiTiet.SelectedItem = can;
                        dgChiTiet.ScrollIntoView(can);
                    }
                }
                txtTenVanBan.Focus();
            }
            catch (Exception ex) when (DichVuCoSo.LaLoiHuy(ex, ct))
            {
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không tải được dữ liệu từ CSDL.", ex);
            }
            finally
            {
                if (ReferenceEquals(_loadCts, cts) || _loadCts == null)
                {
                    if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
                    Mouse.OverrideCursor = null;
                }
            }
        }

        private async Task<List<string>> TaiTinhTrangAnToanAsync(CancellationToken ct)
        {
            try
            {
                return await _service!.TinhTrangTaiLieuAsync(ct);
            }
            catch (OperationCanceledException)
            {
                return new List<string>();
            }
            catch (Exception ex)
            {
                AppLogger.LogWarning("Không tải được danh mục Tình trạng tài liệu", ex);
                return new List<string>();
            }
        }
        #endregion

        #region Xu_ly_Su_kien
        private async void BtnLuu_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            if (_service == null)
            {
                ThongBao.CanhBao("Chưa kết nối được CSDL.");
                return;
            }

            HoSoChiTietItem x = ThuThapDuLieu();
            if (x == null) return;

            int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
            string? pdfMoi = _duongDanPdfChon;
            var ketQuaDem = _ketQuaDem;
            bool goPdf = _goPdfKhiLuu;

            _dangXuLy = true;
            btnLuu.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                if (_dangSua == null)
                {
                    var (idChiTiet, file) = await _service.ThemKemFileAsync(x, pdfMoi, ketQuaDem, idUserThaoTac);
                    x.Id = idChiTiet;
                    if (file != null)
                        x.CapNhatFileDinhKem(file);

                    HasChanges = true;
                    _ds.Add(x);
                    DanhSoThuTu();

                    txtKetQua.Text = "Đã thêm văn bản: " + (x.SoKyHieu ?? x.TenVanBan);
                    DatLaiForm();

                    dgChiTiet.UpdateLayout();
                    dgChiTiet.ScrollIntoView(x);
                    _ = Dispatcher.BeginInvoke(new Action(() => cardDanhSach.BringIntoView()),
                        System.Windows.Threading.DispatcherPriority.Background);
                }
                else
                {
                    x.Id = _dangSua.Id;
                    x.CapNhatFileDinhKem(_dangSua.CoFile && _dangSua.IdFile.HasValue
                        ? new FileDinhKem
                        {
                            IdFile = _dangSua.IdFile.Value,
                            Location = _dangSua.FileLocation,
                            TenGoc = _dangSua.TenFileGoc
                        }
                        : null);

                    int? idFileCanGo = string.IsNullOrWhiteSpace(pdfMoi) && goPdf ? _dangSua.IdFile : null;

                    FileDinhKem? fileMoi = await _service.CapNhatKemFileAsync(x, pdfMoi, ketQuaDem, idFileCanGo, idUserThaoTac);
                    HasChanges = true;

                    if (fileMoi != null)
                        x.CapNhatFileDinhKem(fileMoi);
                    else if (idFileCanGo.HasValue)
                        x.CapNhatFileDinhKem(null);

                    int idx = _ds.IndexOf(_dangSua);
                    x.Stt = _dangSua.Stt;
                    if (idx >= 0) _ds[idx] = x;
                    txtKetQua.Text = "Đã cập nhật văn bản: " + (x.SoKyHieu ?? x.TenVanBan);
                    DatLaiForm();
                }
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Lỗi, chưa lưu được văn bản.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
                _dangXuLy = false;
            }
        }

        private async void BtnChonPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;
            string? duongDan = HoSoFileService.ChonTepPdf();
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            _duongDanPdfChon = duongDan;
            _goPdfKhiLuu = false;
            await DemTrangFileChonAsync(duongDan);
        }

        private async Task DemTrangFileChonAsync(string duongDan)
        {
            _ketQuaDem = null;
            _dangXuLy = true;
            DatTheFile("DaChon", System.IO.Path.GetFileName(duongDan), "Đang đọc file và đếm số trang...");
            spThongKeTrang.Visibility = Visibility.Collapsed;
            try
            {
                var kq = await Task.Run(() => AutoSign.DemTrangPdfHelper.DemMotFilePdf(duongDan));
                _ketQuaDem = kq.ThanhCong ? kq : null;

                if (!kq.ThanhCong)
                {
                    ThongBao.CanhBao(
                        "Không đọc được file PDF để đếm trang:\n" + kq.Loi +
                        "\n\nVẫn có thể đính kèm file, nhưng sẽ không lưu được số lượng khổ giấy.",
                        "Lỗi đếm trang");
                }
                else if (kq.TongSoTrang > 0)
                {
                    txtSoTrang.Text = kq.TongSoTrang.ToString(CultureInfo.InvariantCulture);
                }
            }
            finally
            {
                _dangXuLy = false;
                CapNhatTrangThaiFileForm();
            }
        }

        private void BdFileCard_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            bool hopLe = !_dangXuLy && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop);
            e.Effects = hopLe ? System.Windows.DragDropEffects.Copy : System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        private async void BdFileCard_Drop(object sender, System.Windows.DragEventArgs e)
        {
            if (_dangXuLy || !e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                return;

            var files = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            string duongDan = files[0];
            try
            {
                HoSoFileService.KiemTraPdf(duongDan);
            }
            catch (Exception ex)
            {
                ThongBao.CanhBao(ex.Message, "File PDF không hợp lệ");
                return;
            }

            _duongDanPdfChon = duongDan;
            _goPdfKhiLuu = false;
            await DemTrangFileChonAsync(duongDan);
        }

        private void BtnXemPdf_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(_duongDanPdfChon))
            {
                HoSoFileService.MoAnToan(null, _duongDanPdfChon);
                return;
            }

            if (_dangSua != null && _dangSua.CoFile && !_goPdfKhiLuu)
            {
                HoSoFileService.MoAnToan(_dangSua.FileLocation);
            }
        }

        private void BtnGoPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            if (!string.IsNullOrWhiteSpace(_duongDanPdfChon))
            {
                _duongDanPdfChon = null;
                _ketQuaDem = null;
                CapNhatTrangThaiFileForm();
                return;
            }

            if (_dangSua != null && _dangSua.CoFile)
            {
                _goPdfKhiLuu = !_goPdfKhiLuu;
                CapNhatTrangThaiFileForm();
            }
        }

        private async Task LuuKhoGiaySauKhiUploadAsync(FileDinhKem file, AutoSign.KetQuaDemTrangMotFile? kq)
        {
            if (kq == null || !kq.ThanhCong || file.IdFile <= 0) return;

            try
            {
                await _fileService.LuuSoLuongKhoGiayAsync(
                    file.IdFile, kq.SoTrangA4, kq.SoTrangA3, kq.SoTrangA2, kq.SoTrangA1, kq.SoTrangA0,
                    IdUser ?? PhienDangNhap.IdUser);
            }
            catch (Exception exKg)
            {
                ThongBao.CanhBao(
                    "Đã tải file PDF lên hệ thống, nhưng chưa lưu được số lượng khổ giấy:\n" + exKg.Message,
                    "Lưu ý");
            }
        }

        private void XemFileDong_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || !x.CoFile) return;

            HoSoFileService.MoAnToan(x.FileLocation);
        }

        private async void DinhKemFileDong_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || x.Id <= 0) return;

            string? duongDan = HoSoFileService.ChonTepPdf("Chọn file PDF đính kèm cho văn bản");
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            _dangXuLy = true;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                var kqDem = await Task.Run(() => AutoSign.DemTrangPdfHelper.DemMotFilePdf(duongDan));
                if (!kqDem.ThanhCong)
                    ThongBao.CanhBao("Không đọc được file PDF để đếm trang:\n" + kqDem.Loi, "Lỗi đếm trang");

                FileDinhKem file = await _fileService.ThemPdfKemKhoGiayAsync(
                    x.Id, IdHoSo, duongDan, kqDem.ThanhCong ? kqDem : null, IdUser ?? PhienDangNhap.IdUser);
                HasChanges = true;
                x.CapNhatFileDinhKem(file);
                dgChiTiet.Items.Refresh();

                if (kqDem.ThanhCong && !x.SoTrangVB.HasValue && kqDem.TongSoTrang > 0 && _service != null)
                {
                    try
                    {
                        x.SoTrangVB = kqDem.TongSoTrang;
                        await _service.CapNhatAsync(x);
                        HasChanges = true;
                        dgChiTiet.Items.Refresh();
                        CapNhatTong();
                    }
                    catch
                    {
                    }
                }

                if (ReferenceEquals(x, _dangSua))
                {
                    _duongDanPdfChon = null;
                    _goPdfKhiLuu = false;
                    _ketQuaDem = null;
                    CapNhatTrangThaiFileForm();
                }

                txtKetQua.Text = "Đã đính kèm file PDF: " + file.TenGoc
                    + (kqDem.ThanhCong ? " (" + kqDem.TongSoTrang + " trang)" : "");
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đính kèm được file PDF.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                _dangXuLy = false;
            }
        }
        #endregion

        private HoSoChiTietItem ThuThapDuLieu()
        {
            string ten = txtTenVanBan.Text.Trim();

            string trichYeu = txtTrichYeu.Text.Trim();
            if (trichYeu.Length == 0) { ThongBao.BaoThieu("Vui lòng nhập Trích yếu nội dung.", txtTrichYeu); return null; }

            int? soTrang;
            if (!NhapLieu.DocSoNguyenKhongAm(txtSoTrang, "Số trang", out soTrang)) return null;

            return new HoSoChiTietItem
            {
                IdHoSo = IdHoSo,
                SoKyHieu = NhapLieu.NullNeuRong(txtSoKyHieu.Text),
                TenVanBan = ten,
                NgayVanBan = dpNgayVanBan.SelectedDate,
                CoQuanBanHanh = NhapLieu.NullNeuRong(txtCoQuan.Text),
                TacGia = NhapLieu.NullNeuRong(txtTacGia.Text),
                TrichYeu = trichYeu,
                SoTrangVB = soTrang,
                LoaiBan = cboLoaiBan.SelectedItem as string,
                TinhTrangTL = cboTinhTrang.SelectedItem as string,
                GhiChu = NhapLieu.NullNeuRong(txtGhiChu.Text)
            };
        }

        private void DgChiTiet_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_boQuaSelectionChanged) return;

            var x = dgChiTiet.SelectedItem as HoSoChiTietItem;
            if (x == null) return;

            NapDongLenForm(x, null);
        }

        private void NapDongLenForm(HoSoChiTietItem x, string? pdfTamGiuLai, AutoSign.KetQuaDemTrangMotFile? ketQuaDemTam = null)
        {
            _dangSua = x;
            _duongDanPdfChon = pdfTamGiuLai;
            _ketQuaDem = ketQuaDemTam;
            _goPdfKhiLuu = false;

            txtSoKyHieu.Text = x.SoKyHieu ?? "";
            txtTenVanBan.Text = x.TenVanBan ?? "";
            dpNgayVanBan.SelectedDate = x.NgayVanBan;
            txtCoQuan.Text = x.CoQuanBanHanh ?? "";
            txtTacGia.Text = x.TacGia ?? "";
            txtTrichYeu.Text = x.TrichYeu ?? "";
            txtSoTrang.Text = x.SoTrangVB.HasValue ? x.SoTrangVB.Value.ToString(CultureInfo.InvariantCulture) : "";
            txtGhiChu.Text = x.GhiChu ?? "";
            ChonGiaTri(cboLoaiBan, x.LoaiBan);
            ChonGiaTri(cboTinhTrang, x.TinhTrangTL);

            txtTieuDeForm.Text = "Sửa văn bản số " + x.Stt;
            btnLuu.Content = "CẬP NHẬT";
            CapNhatTrangThaiFileForm();
        }

        private void ChonDongKhongResetFileTam(HoSoChiTietItem x, string pdfPending, AutoSign.KetQuaDemTrangMotFile? ketQuaDem)
        {
            _boQuaSelectionChanged = true;
            try
            {
                dgChiTiet.SelectedItem = x;
                dgChiTiet.ScrollIntoView(x);
            }
            finally
            {
                _boQuaSelectionChanged = false;
            }

            NapDongLenForm(x, pdfPending, ketQuaDem);
        }

        private void CapNhatTrangThaiFileForm()
        {
            if (!string.IsNullOrWhiteSpace(_duongDanPdfChon))
            {
                string ten = System.IO.Path.GetFileName(_duongDanPdfChon);
                string kichThuoc = DinhDangDungLuong(_duongDanPdfChon);
                string moTa = string.IsNullOrEmpty(kichThuoc)
                    ? _duongDanPdfChon
                    : kichThuoc + "  •  Sẽ tải lên khi bấm Lưu / Cập nhật";

                DatTheFile("DaChon", ten, moTa);
                HienThiThongKeTrang(_ketQuaDem);
                return;
            }

            if (_dangSua != null && _dangSua.CoFile)
            {
                if (_goPdfKhiLuu)
                {
                    DatTheFile("SeGo", "Sẽ gỡ file \"" + _dangSua.TenFileHienThi + "\"", "Thay đổi sẽ được áp dụng khi bấm CẬP NHẬT (hoặc bấm Hoàn tác)");
                    HienThiThongKeTrang(null);
                }
                else
                {
                    DatTheFile("DaCoFile", _dangSua.TenFileHienThi, "Đã đính kèm trên hệ thống  •  Bấm Xem PDF để mở hoặc Đổi PDF...");
                    HienThiThongKeTrang(null);
                    if (_dangSua.IdFile.HasValue)
                        _ = NapThongKeKhoGiayDaLuuAsync(_dangSua.IdFile.Value, _dangSua.FileLocation);
                }
                return;
            }

            DatTheFile("Trong", "Chưa chọn file PDF", "Kéo thả file .pdf vào thẻ này hoặc bấm Chọn PDF... (tối đa 100 MB)");
            HienThiThongKeTrang(null);
        }

        private async Task NapThongKeKhoGiayDaLuuAsync(int idFile, string? fileLocation)
        {
            if (idFile <= 0) return;

            AutoSign.KetQuaDemTrangMotFile? kq = null;
            try
            {
                kq = await _fileService.LaySoLuongKhoGiayAsync(idFile);

                if ((kq == null || kq.TongSoTrang <= 0) && !string.IsNullOrWhiteSpace(fileLocation))
                {
                    string loc = fileLocation!;
                    kq = await Task.Run(() =>
                    {
                        try
                        {
                            string full = HoSoFileService.DuongDanDayDu(loc);
                            return System.IO.File.Exists(full) ? AutoSign.DemTrangPdfHelper.DemMotFilePdf(full) : null;
                        }
                        catch
                        {
                            return null;
                        }
                    });
                }
            }
            catch
            {
                return;
            }

            if (kq != null && kq.ThanhCong && kq.TongSoTrang > 0 &&
                string.IsNullOrWhiteSpace(_duongDanPdfChon) &&
                !_goPdfKhiLuu &&
                _dangSua != null &&
                _dangSua.IdFile == idFile)
            {
                HienThiThongKeTrang(kq);
            }
        }

        private void HienThiThongKeTrang(AutoSign.KetQuaDemTrangMotFile? kq)
        {
            if (kq == null || !kq.ThanhCong || kq.TongSoTrang <= 0)
            {
                spThongKeTrang.ToolTip = null;
                spThongKeTrang.Visibility = Visibility.Collapsed;
                return;
            }

            txtChipTong.Text = "Tổng " + kq.TongSoTrang + " trang";
            txtChipA4.Text = "A4  " + kq.SoTrangA4;
            txtChipA3.Text = "A3  " + kq.SoTrangA3;
            txtChipA2.Text = "A2  " + kq.SoTrangA2;
            txtChipA1.Text = "A1  " + kq.SoTrangA1;
            txtChipA0.Text = "A0  " + kq.SoTrangA0;
            spThongKeTrang.ToolTip = string.IsNullOrWhiteSpace(kq.ChiTietTrang) ? null : kq.ChiTietTrang;
            spThongKeTrang.Visibility = Visibility.Visible;
        }

        private void DatTheFile(string trangThai, string tieuDe, string moTaPhu)
        {
            bdFileCard.Tag = trangThai;
            txtFilePdf.Text = tieuDe;
            txtFilePdfPhu.Text = moTaPhu;
        }

        private static SolidColorBrush BrushHex(string hex)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            return new SolidColorBrush(color);
        }

        private static string DinhDangDungLuong(string duongDan)
        {
            try
            {
                var fi = new System.IO.FileInfo(duongDan);
                if (!fi.Exists) return string.Empty;
                if (fi.Length < 1024) return fi.Length + " B";
                if (fi.Length < 1024 * 1024) return (fi.Length / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
                return (fi.Length / (1024.0 * 1024.0)).ToString("0.##", CultureInfo.InvariantCulture) + " MB";
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void ChonGiaTri(ComboBox cbo, string giaTri)
        {
            if (string.IsNullOrWhiteSpace(giaTri)) { cbo.SelectedIndex = -1; return; }
            var ds = cbo.ItemsSource as List<string>;
            if (ds != null && !ds.Contains(giaTri))
            {
                ds = new List<string>(ds) { giaTri };
                cbo.ItemsSource = ds;
            }
            cbo.SelectedItem = giaTri;
        }

        private async void XoaChiTiet_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || _service == null) return;

            if (!ThongBao.XacNhan("Xóa văn bản \"" + (x.TenVanBan ?? "") + "\" khỏi hồ sơ?", "Xác nhận xóa", macDinh: MessageBoxResult.No)) return;

            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                await _service.XoaAsync(x.Id, IdHoSo);
                HasChanges = true;
                bool dangSuaDong = ReferenceEquals(x, _dangSua);
                _ds.Remove(x);
                DanhSoThuTu();
                if (dangSuaDong) DatLaiForm();
                txtKetQua.Text = "Đã xóa văn bản.";
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không xóa được văn bản.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void BtnNhapMoi_Click(object sender, RoutedEventArgs e)
        {
            DatLaiForm();
            txtKetQua.Text = "";
        }

        private void DatLaiForm()
        {
            _dangSua = null;
            _duongDanPdfChon = null;
            _ketQuaDem = null;
            _goPdfKhiLuu = false;
            dgChiTiet.SelectedItem = null;

            txtSoKyHieu.Clear();
            txtTenVanBan.Clear();
            dpNgayVanBan.SelectedDate = null;
            txtCoQuan.Clear();
            txtTacGia.Clear();
            txtTrichYeu.Clear();
            txtSoTrang.Clear();
            txtGhiChu.Clear();
            cboLoaiBan.SelectedIndex = -1;
            cboTinhTrang.SelectedIndex = -1;

            txtTieuDeForm.Text = "Thêm văn bản mới";
            btnLuu.Content = "+ THÊM VĂN BẢN";
            CapNhatTrangThaiFileForm();
            txtSoKyHieu.Focus();
        }

        private void BtnDong_Click(object sender, RoutedEventArgs e)
        {
            YeuCauDong();
        }

        private void YeuCauDong()
        {
            var h = DongYeuCau;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void DanhSoThuTu()
        {
            int i = 0;
            foreach (var x in _ds) x.Stt = ++i;
            dgChiTiet.Items.Refresh();
            CapNhatTong();
        }

        private void CapNhatTong()
        {
            int tongTrang = _ds.Sum(x => x.SoTrangVB ?? 0);
            txtTong.Text = "Tổng số: " + _ds.Count + " văn bản  |  " + tongTrang + " trang";
            txtTrong.Visibility = _ds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SoNguyen_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            NhapLieu.ChiNhapSo(sender, e);
        }
    }
}