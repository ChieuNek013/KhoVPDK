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
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using UserControl = System.Windows.Controls.UserControl;

namespace UI
{

    public partial class NhapVanBanHoSo : UserControl
    {
        #region Khai_bao_Bien
        private sealed class TheFilePdfItem
        {
            public int? IdFileDaLuu { get; set; }
            public string DuongDanTam { get; set; } = string.Empty;
            public string FileLocation { get; set; } = string.Empty;
            public string TenFile { get; set; } = string.Empty;
            public string DungLuong { get; set; } = string.Empty;
            public AutoSign.KetQuaDemTrangMotFile? KhoGiay { get; set; }

            public bool LaFileMoi => !IdFileDaLuu.HasValue;

            public string TenHienThi
            {
                get
                {
                    if (KhoGiay != null && KhoGiay.ThanhCong && KhoGiay.TongSoTrang > 0)
                        return TenFile + " (" + KhoGiay.TongSoTrang + " tr)";
                    return TenFile;
                }
            }

            public string ChuThich
            {
                get
                {
                    if (LaFileMoi)
                    {
                        string kich = string.IsNullOrEmpty(DungLuong) ? string.Empty : " · " + DungLuong;
                        return TenFile + kich + "\nMới chọn (sẽ tải lên khi bấm Lưu / Cập nhật)\n" + DuongDanTam;
                    }
                    return TenFile + "\nĐã lưu trên hệ thống (bấm vào tên để mở, bấm × để gỡ khi cập nhật)";
                }
            }
        }

        private ObservableCollection<HoSoChiTietItem> _ds = new ObservableCollection<HoSoChiTietItem>();
        private readonly ObservableCollection<TheFilePdfItem> _dsTheFilePdf = new ObservableCollection<TheFilePdfItem>();
        private readonly List<int> _dsIdFileCanGo = new List<int>();
        private readonly HoSoFileService _fileService = new HoSoFileService();
        private readonly ExcelVanBanService _excelService = new ExcelVanBanService();
        private HoSoChiTietService? _service;
        private CancellationTokenSource? _loadCts;
        private HoSoChiTietItem? _dangSua;
        private string? _duongDanExcelChon;
        private string? _soHoSoHienTai;
        private KetQuaKiemTraExcel? _ketQuaExcel;
        private bool _dangXuLy;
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
            icDanhSachFilePdf.ItemsSource = _dsTheFilePdf;
            _ds.CollectionChanged += (s, e) => CapNhatTong();

            cboLoaiBan.ItemsSource = new List<string>(HoSoChiTietService.LoaiBanTen);

            CuonTrangMuot.Gan(this, dgChiTiet);
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: true, oDauTien: txtSoKyHieu, nutLuu: btnLuu);
            PreviewKeyDown += NhapVanBanHoSo_PreviewKeyDown;
            CapNhatChiBaoViTri();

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

                _soHoSoHienTai = hs.SoHoSo;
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
                CapNhatChiBaoViTri();
                txtSoKyHieu.Focus();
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
            var dsPdfMoi = _dsTheFilePdf
                .Where(f => f.LaFileMoi && !string.IsNullOrWhiteSpace(f.DuongDanTam))
                .Select(f => (f.DuongDanTam, f.KhoGiay))
                .ToList();
            var dsIdGo = _dsIdFileCanGo.ToList();

            _dangXuLy = true;
            btnLuu.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                if (_dangSua == null)
                {
                    var (idChiTiet, files) = await _service.ThemKemNhieuFileAsync(x, dsPdfMoi, idUserThaoTac);
                    x.Id = idChiTiet;
                    x.GanDanhSachFile(files);

                    HasChanges = true;
                    _ds.Add(x);
                    DanhSoThuTu();

                    txtKetQua.Text = "Đã thêm văn bản  " + x.Stt + ": " + (x.SoKyHieu ?? x.TenVanBan);
                    DatLaiForm();

                    dgChiTiet.UpdateLayout();
                    dgChiTiet.ScrollIntoView(x);
                }
                else
                {
                    x.Id = _dangSua.Id;
                    x.GanDanhSachFile(_dangSua.DanhSachFile);

                    List<FileDinhKem> filesMoi = await _service.CapNhatKemNhieuFileAsync(x, dsPdfMoi, dsIdGo, idUserThaoTac);
                    HasChanges = true;

                    if (dsIdGo.Count > 0)
                        x.XoaFileKhoiDanhSach(dsIdGo);
                    if (filesMoi.Count > 0)
                        x.ThemNhieuFileVaoDanhSach(filesMoi);

                    int idx = _ds.IndexOf(_dangSua);
                    x.Stt = _dangSua.Stt;
                    if (idx >= 0) _ds[idx] = x;
                    txtKetQua.Text = "Đã cập nhật văn bản #" + x.Stt + ": " + (x.SoKyHieu ?? x.TenVanBan);
                    DatLaiForm();
                    dgChiTiet.UpdateLayout();
                    dgChiTiet.ScrollIntoView(x);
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
            List<string> dsChon = HoSoFileService.ChonNhieuTepPdf("Chọn file PDF (có thể chọn nhiều file)");
            if (dsChon.Count == 0) return;

            await ThemNhieuFileTamAsync(dsChon);
        }

        private async Task ThemNhieuFileTamAsync(IEnumerable<string> duongDans)
        {
            var moiThem = new List<TheFilePdfItem>();
            foreach (string duongDan in duongDans)
            {
                if (string.IsNullOrWhiteSpace(duongDan)) continue;
                bool daCo = _dsTheFilePdf.Any(f =>
                    f.LaFileMoi && string.Equals(f.DuongDanTam, duongDan, StringComparison.OrdinalIgnoreCase));
                if (daCo) continue;

                var item = new TheFilePdfItem
                {
                    DuongDanTam = duongDan,
                    TenFile = System.IO.Path.GetFileName(duongDan),
                    DungLuong = DinhDangDungLuong(duongDan)
                };
                _dsTheFilePdf.Add(item);
                moiThem.Add(item);
            }

            if (moiThem.Count == 0)
            {
                CapNhatTrangThaiFileForm();
                return;
            }

            _dangXuLy = true;
            DatTheFile("DaChon", "Đang đọc " + moiThem.Count + " file PDF...", "Đang đếm số trang cho các file vừa chọn...");
            svDanhSachFilePdf.Visibility = Visibility.Visible;
            var loiDem = new List<string>();
            try
            {
                foreach (var item in moiThem)
                {
                    string path = item.DuongDanTam;
                    var kq = await Task.Run(() => AutoSign.DemTrangPdfHelper.DemMotFilePdf(path));
                    if (kq.ThanhCong)
                        item.KhoGiay = kq;
                    else
                        loiDem.Add(item.TenFile + ": " + kq.Loi);
                }

                if (loiDem.Count > 0)
                {
                    ThongBao.CanhBao(
                        "Không đọc được một số file PDF để đếm trang:\n- " + string.Join("\n- ", loiDem) +
                        "\n\nVẫn có thể đính kèm file, nhưng sẽ không lưu được số lượng khổ giấy cho các file trên.",
                        "Lỗi đếm trang");
                }
            }
            finally
            {
                _dangXuLy = false;
                icDanhSachFilePdf.Items.Refresh();
                CapNhatTrangThaiFileForm();
                CapNhatSoTrangTuDong();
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

            var hopLe = new List<string>();
            var loi = new List<string>();
            foreach (string duongDan in files)
            {
                try
                {
                    HoSoFileService.KiemTraPdf(duongDan);
                    hopLe.Add(duongDan);
                }
                catch (Exception ex)
                {
                    loi.Add(System.IO.Path.GetFileName(duongDan) + ": " + ex.Message);
                }
            }

            if (loi.Count > 0)
            {
                ThongBao.CanhBao(
                    "Một số file không hợp lệ đã bị bỏ qua:\n- " + string.Join("\n- ", loi),
                    "File PDF không hợp lệ");
            }

            if (hopLe.Count > 0)
                await ThemNhieuFileTamAsync(hopLe);
        }

        private void BtnMoTheFilePdf_Click(object sender, RoutedEventArgs e)
        {
            var the = ((FrameworkElement)sender).DataContext as TheFilePdfItem;
            if (the == null) return;

            if (the.LaFileMoi)
                HoSoFileService.MoAnToan(null, the.DuongDanTam);
            else
                HoSoFileService.MoAnToan(the.FileLocation);
        }

        private void BtnBoTheFilePdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            var the = ((FrameworkElement)sender).DataContext as TheFilePdfItem;
            if (the == null) return;

            if (!the.LaFileMoi && the.IdFileDaLuu.HasValue && !_dsIdFileCanGo.Contains(the.IdFileDaLuu.Value))
                _dsIdFileCanGo.Add(the.IdFileDaLuu.Value);

            _dsTheFilePdf.Remove(the);
            CapNhatTrangThaiFileForm();
            CapNhatSoTrangTuDong();
        }

        public static bool ThuLaySttTuTenFilePdf(string? tenFile, out int stt)
        {
            stt = 0;
            if (string.IsNullOrWhiteSpace(tenFile)) return false;

            string tenKhongDuoi = System.IO.Path.GetFileNameWithoutExtension(tenFile).Trim();
            if (tenKhongDuoi.Length == 0) return false;

            foreach (char c in tenKhongDuoi)
            {
                if (c < '0' || c > '9') return false;
            }

            return int.TryParse(tenKhongDuoi, NumberStyles.None, CultureInfo.InvariantCulture, out stt) && stt > 0;
        }

        private async void BtnLuuFilePdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            if (IdHoSo <= 0)
            {
                ThongBao.CanhBao("Chưa xác định hồ sơ cần lưu file.");
                return;
            }

            List<TheFilePdfItem> dsMoi = _dsTheFilePdf
                .Where(f => f.LaFileMoi && !string.IsNullOrWhiteSpace(f.DuongDanTam))
                .ToList();

            if (dsMoi.Count == 0)
            {
                ThongBao.CanhBao("Chưa có file PDF mới nào để lưu.");
                return;
            }

            if (_ds.Count == 0)
            {
                ThongBao.CanhBao("Danh sách văn bản đang trống, chưa có STT tương ứng để lưu file.");
                return;
            }

            var dsKhop = new List<(TheFilePdfItem The, HoSoChiTietItem Dong)>();
            var dsKhongKhop = new List<TheFilePdfItem>();

            foreach (TheFilePdfItem the in dsMoi)
            {
                if (ThuLaySttTuTenFilePdf(the.TenFile, out int sttFile))
                {
                    HoSoChiTietItem? dong = _ds.FirstOrDefault(d => d.Stt == sttFile && d.Id > 0);
                    if (dong != null)
                    {
                        dsKhop.Add((the, dong));
                        continue;
                    }
                }
                dsKhongKhop.Add(the);
            }

            if (dsKhop.Count == 0)
            {
                string dsTenLoi = string.Join("\n- ", dsKhongKhop.Select(f => f.TenFile));
                ThongBao.CanhBao(
                    "Không có file PDF nào có tên trùng với STT trong danh sách hiển thị:\n- " + dsTenLoi +
                    "\n\nTên file phải trùng đúng STT (VD: 1.pdf ứng với STT 1).",
                    "Không trùng STT");
                return;
            }

            var nhomTheoDong = dsKhop
                .OrderBy(x => x.Dong.Stt)
                .GroupBy(x => x.Dong)
                .ToList();

            int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
            int soFileDaLuu = 0;
            var sttDaLuu = new List<int>();
            var loiLuu = new List<string>();

            _dangXuLy = true;
            btnLuuFilePdf.IsEnabled = false;
            btnLuu.IsEnabled = false;
            btnNhapMoi.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                foreach (var nhom in nhomTheoDong)
                {
                    HoSoChiTietItem dong = nhom.Key;
                    List<TheFilePdfItem> filesCuaDong = nhom.Select(x => x.The).ToList();
                    var dsGui = filesCuaDong
                        .Select(f => (f.DuongDanTam, f.KhoGiay))
                        .ToList();

                    try
                    {
                        List<FileDinhKem> dsDaLuu = await _fileService.ThemNhieuPdfKemKhoGiayAsync(
                            dong.Id, IdHoSo, dsGui, idUserThaoTac);

                        HasChanges = true;
                        dong.ThemNhieuFileVaoDanhSach(dsDaLuu);
                        soFileDaLuu += dsDaLuu.Count;
                        sttDaLuu.Add(dong.Stt);

                        int tongTrangMoi = filesCuaDong
                            .Where(f => f.KhoGiay != null && f.KhoGiay.ThanhCong && f.KhoGiay.TongSoTrang > 0)
                            .Sum(f => f.KhoGiay!.TongSoTrang);

                        if (tongTrangMoi > 0 && !dong.SoTrangVB.HasValue && _service != null)
                        {
                            int? soTrangCu = dong.SoTrangVB;
                            try
                            {
                                dong.SoTrangVB = tongTrangMoi;
                                await _service.CapNhatAsync(dong);
                            }
                            catch
                            {
                                dong.SoTrangVB = soTrangCu;
                            }
                        }

                        foreach (TheFilePdfItem theDaLuu in filesCuaDong)
                            _dsTheFilePdf.Remove(theDaLuu);

                        if (ReferenceEquals(dong, _dangSua))
                        {
                            for (int i = 0; i < dsDaLuu.Count; i++)
                            {
                                FileDinhKem f = dsDaLuu[i];
                                AutoSign.KetQuaDemTrangMotFile? kg = i < filesCuaDong.Count ? filesCuaDong[i].KhoGiay : null;
                                _dsTheFilePdf.Add(new TheFilePdfItem
                                {
                                    IdFileDaLuu = f.IdFile,
                                    FileLocation = f.Location,
                                    TenFile = f.TenHienThi,
                                    KhoGiay = kg
                                });
                            }
                        }
                    }
                    catch (Exception exDong)
                    {
                        loiLuu.Add("STT " + dong.Stt + ": " + exDong.Message);
                    }
                }

                dgChiTiet.Items.Refresh();
                CapNhatTong();
                CapNhatTrangThaiFileForm();

                string ketQua = soFileDaLuu > 0
                    ? "Đã lưu " + soFileDaLuu + " file PDF vào STT: " + string.Join(", ", sttDaLuu) + "."
                    : "Chưa lưu được file PDF nào.";
                txtKetQua.Text = ketQua;

                var chiTietThongBao = new List<string> { ketQua };
                if (dsKhongKhop.Count > 0)
                {
                    chiTietThongBao.Add(
                        "Không lưu " + dsKhongKhop.Count + " file do tên không trùng STT trong danh sách:\n- " +
                        string.Join("\n- ", dsKhongKhop.Select(f => f.TenFile)));
                }
                if (loiLuu.Count > 0)
                {
                    chiTietThongBao.Add("Lỗi khi lưu:\n- " + string.Join("\n- ", loiLuu));
                }

                if (dsKhongKhop.Count > 0 || loiLuu.Count > 0)
                    ThongBao.CanhBao(string.Join("\n\n", chiTietThongBao), "Kết quả lưu file PDF");
                else
                    ThongBao.ThongTin(ketQua, "Lưu file thành công");
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnLuu.IsEnabled = true;
                btnNhapMoi.IsEnabled = true;
                _dangXuLy = false;
                btnLuuFilePdf.ClearValue(IsEnabledProperty);
            }
        }

        private void BtnXemPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dsTheFilePdf.Count == 0) return;

            if (_dsTheFilePdf.Count == 1)
            {
                var duyNhat = _dsTheFilePdf[0];
                if (duyNhat.LaFileMoi)
                    HoSoFileService.MoAnToan(null, duyNhat.DuongDanTam);
                else
                    HoSoFileService.MoAnToan(duyNhat.FileLocation);
                return;
            }

            var menu = new ContextMenu();
            foreach (TheFilePdfItem f in _dsTheFilePdf)
            {
                TheFilePdfItem muc = f;
                var item = new MenuItem { Header = muc.TenHienThi };
                item.Click += (s, ev) =>
                {
                    if (muc.LaFileMoi)
                        HoSoFileService.MoAnToan(null, muc.DuongDanTam);
                    else
                        HoSoFileService.MoAnToan(muc.FileLocation);
                };
                menu.Items.Add(item);
            }
            menu.PlacementTarget = btnXemPdf;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void BtnGoPdf_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            if (_dsTheFilePdf.Count > 0)
            {
                foreach (var f in _dsTheFilePdf)
                {
                    if (!f.LaFileMoi && f.IdFileDaLuu.HasValue && !_dsIdFileCanGo.Contains(f.IdFileDaLuu.Value))
                        _dsIdFileCanGo.Add(f.IdFileDaLuu.Value);
                }
                _dsTheFilePdf.Clear();
                CapNhatTrangThaiFileForm();
                CapNhatSoTrangTuDong();
                return;
            }

            if (_dangSua != null && _dsIdFileCanGo.Count > 0)
            {
                _dsIdFileCanGo.Clear();
                NapDanhSachTheTuDongDangSua();
                CapNhatTrangThaiFileForm();
            }
        }

        private void XemFileDong_Click(object sender, RoutedEventArgs e)
        {
            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || !x.CoFile) return;

            if (x.DanhSachFile.Count > 0)
                HoSoFileService.MoTheoDanhSach(sender as FrameworkElement, x.DanhSachFile);
            else
                HoSoFileService.MoAnToan(x.FileLocation);
        }

        private async void DinhKemFileDong_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            var x = ((FrameworkElement)sender).DataContext as HoSoChiTietItem;
            if (x == null || x.Id <= 0) return;

            List<string> dsChon = HoSoFileService.ChonNhieuTepPdf("Chọn file PDF đính kèm cho văn bản (chọn được nhiều file)");
            if (dsChon.Count == 0) return;

            _dangXuLy = true;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                var dsGui = new List<(string DuongDan, AutoSign.KetQuaDemTrangMotFile? KhoGiay)>(dsChon.Count);
                var loiDem = new List<string>();
                int tongTrangMoi = 0;

                foreach (string duongDan in dsChon)
                {
                    var kqDem = await Task.Run(() => AutoSign.DemTrangPdfHelper.DemMotFilePdf(duongDan));
                    if (kqDem.ThanhCong)
                    {
                        tongTrangMoi += kqDem.TongSoTrang;
                        dsGui.Add((duongDan, kqDem));
                    }
                    else
                    {
                        loiDem.Add(System.IO.Path.GetFileName(duongDan) + ": " + kqDem.Loi);
                        dsGui.Add((duongDan, null));
                    }
                }

                if (loiDem.Count > 0)
                    ThongBao.CanhBao("Không đọc được một số file PDF để đếm trang:\n- " + string.Join("\n- ", loiDem), "Lỗi đếm trang");

                List<FileDinhKem> dsDaLuu = await _fileService.ThemNhieuPdfKemKhoGiayAsync(
                    x.Id, IdHoSo, dsGui, IdUser ?? PhienDangNhap.IdUser);
                HasChanges = true;
                x.ThemNhieuFileVaoDanhSach(dsDaLuu);
                dgChiTiet.Items.Refresh();

                if (tongTrangMoi > 0 && !x.SoTrangVB.HasValue && _service != null)
                {
                    try
                    {
                        x.SoTrangVB = tongTrangMoi;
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
                    foreach (FileDinhKem f in dsDaLuu)
                    {
                        _dsTheFilePdf.Add(new TheFilePdfItem
                        {
                            IdFileDaLuu = f.IdFile,
                            FileLocation = f.Location,
                            TenFile = f.TenHienThi
                        });
                    }
                    CapNhatTrangThaiFileForm();
                }

                txtKetQua.Text = dsDaLuu.Count == 1
                    ? "Đã đính kèm file PDF: " + dsDaLuu[0].TenGoc + (tongTrangMoi > 0 ? " (" + tongTrangMoi + " trang)" : "")
                    : "Đã đính kèm " + dsDaLuu.Count + " file PDF" + (tongTrangMoi > 0 ? " (" + tongTrangMoi + " trang)" : "");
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
            if (_dangXuLy) return;
            var x = dgChiTiet.SelectedItem as HoSoChiTietItem;
            if (x == null) return;

            NapDongLenForm(x);
        }

        private void NapDongLenForm(HoSoChiTietItem x)
        {
            _dangSua = x;
            _dsIdFileCanGo.Clear();
            NapDanhSachTheTuDongDangSua();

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
            CapNhatChiBaoViTri();
            CapNhatTrangThaiFileForm();
            _ = NapThongKeKhoGiayDaLuuAsync(x.Id);
        }

        private void NapDanhSachTheTuDongDangSua()
        {
            _dsTheFilePdf.Clear();
            if (_dangSua == null) return;

            if (_dangSua.DanhSachFile.Count > 0)
            {
                foreach (FileDinhKem f in _dangSua.DanhSachFile)
                {
                    _dsTheFilePdf.Add(new TheFilePdfItem
                    {
                        IdFileDaLuu = f.IdFile,
                        FileLocation = f.Location,
                        TenFile = f.TenHienThi
                    });
                }
            }
            else if (_dangSua.CoFile && _dangSua.IdFile.HasValue)
            {
                _dsTheFilePdf.Add(new TheFilePdfItem
                {
                    IdFileDaLuu = _dangSua.IdFile.Value,
                    FileLocation = _dangSua.FileLocation,
                    TenFile = _dangSua.TenFileHienThi
                });
            }
        }

        private void CapNhatTrangThaiFileForm()
        {
            int tong = _dsTheFilePdf.Count;
            int soMoi = _dsTheFilePdf.Count(f => f.LaFileMoi);
            int soDaLuu = tong - soMoi;
            int soSeGo = _dsIdFileCanGo.Count;

            svDanhSachFilePdf.Visibility = tong > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (tong > 0)
            {
                string trangThai = soMoi > 0 ? "DaChon" : "DaCoFile";
                string tieuDe = tong == 1
                    ? _dsTheFilePdf[0].TenFile
                    : "Đã chọn " + tong + " file PDF";

                string moTa;
                if (soMoi > 0 && soDaLuu > 0)
                    moTa = soDaLuu + " đã lưu · " + soMoi + " file mới (bấm × trên từng thẻ để bỏ)";
                else if (soMoi > 0)
                    moTa = soMoi + " file mới sẽ tải lên khi bấm Lưu / Cập nhật (bấm × trên thẻ để bỏ)";
                else
                    moTa = soDaLuu + " file đã lưu trên hệ thống (bấm tên để mở, bấm × để gỡ)";

                if (soSeGo > 0)
                    moTa += " · sẽ gỡ " + soSeGo + " file";

                DatTheFile(trangThai, tieuDe, moTa);
                HienThiThongKeTrang(TongHopKhoGiayForm());
                return;
            }

            if (soSeGo > 0)
            {
                DatTheFile("SeGo", "Sẽ gỡ " + soSeGo + " file PDF đã đính kèm", "Thay đổi sẽ áp dụng khi bấm CẬP NHẬT (hoặc bấm Hoàn tác)");
                HienThiThongKeTrang(null);
                return;
            }

            DatTheFile("Trong", "Chưa chọn file PDF", "Kéo thả nhiều file .pdf vào thẻ này hoặc bấm Chọn PDF... (tối đa 100 MB/file)");
            HienThiThongKeTrang(null);
        }

        private AutoSign.KetQuaDemTrangMotFile? TongHopKhoGiayForm()
        {
            int a4 = 0, a3 = 0, a2 = 0, a1 = 0, a0 = 0;
            bool coDuLieu = false;
            var chiTiet = new List<string>();

            foreach (var f in _dsTheFilePdf)
            {
                if (f.KhoGiay == null || !f.KhoGiay.ThanhCong || f.KhoGiay.TongSoTrang <= 0) continue;
                coDuLieu = true;
                a4 += f.KhoGiay.SoTrangA4;
                a3 += f.KhoGiay.SoTrangA3;
                a2 += f.KhoGiay.SoTrangA2;
                a1 += f.KhoGiay.SoTrangA1;
                a0 += f.KhoGiay.SoTrangA0;
                chiTiet.Add(f.TenFile + ": " + f.KhoGiay.TongSoTrang + " trang");
            }

            if (!coDuLieu) return null;

            return new AutoSign.KetQuaDemTrangMotFile
            {
                SoTrangA4 = a4,
                SoTrangA3 = a3,
                SoTrangA2 = a2,
                SoTrangA1 = a1,
                SoTrangA0 = a0,
                ChiTietTrang = string.Join("\n", chiTiet)
            };
        }

        private void CapNhatSoTrangTuDong()
        {
            var tong = TongHopKhoGiayForm();
            if (tong != null && tong.TongSoTrang > 0)
                txtSoTrang.Text = tong.TongSoTrang.ToString(CultureInfo.InvariantCulture);
        }

        private async Task NapThongKeKhoGiayDaLuuAsync(int idChiTiet)
        {
            var dsCanDoc = _dsTheFilePdf.Where(f => !f.LaFileMoi && f.IdFileDaLuu.HasValue && f.KhoGiay == null).ToList();
            if (dsCanDoc.Count == 0) return;

            bool coCapNhat = false;
            foreach (var the in dsCanDoc)
            {
                if (_dangSua == null || _dangSua.Id != idChiTiet) return;
                int idFile = the.IdFileDaLuu!.Value;
                AutoSign.KetQuaDemTrangMotFile? kq = null;
                try
                {
                    kq = await _fileService.LaySoLuongKhoGiayAsync(idFile);
                    if ((kq == null || kq.TongSoTrang <= 0) && !string.IsNullOrWhiteSpace(the.FileLocation))
                    {
                        string loc = the.FileLocation;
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
                }

                if (_dangSua == null || _dangSua.Id != idChiTiet) return;
                if (kq != null && kq.ThanhCong && kq.TongSoTrang > 0)
                {
                    the.KhoGiay = kq;
                    coCapNhat = true;
                }
            }

            if (coCapNhat && _dangSua != null && _dangSua.Id == idChiTiet)
            {
                icDanhSachFilePdf.Items.Refresh();
                HienThiThongKeTrang(TongHopKhoGiayForm());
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
            if (_dangXuLy) return;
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
            if (_dangXuLy) return;
            DatLaiForm();
            txtKetQua.Text = "";
        }

        private void DatLaiForm()
        {
            _dangSua = null;
            _dsTheFilePdf.Clear();
            _dsIdFileCanGo.Clear();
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
            CapNhatChiBaoViTri();
            CapNhatTrangThaiFileForm();
            txtSoKyHieu.Focus();
        }

        private void NhapVanBanHoSo_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (bdNhapExcel.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    bdNhapExcel.Visibility = Visibility.Collapsed;
                }
                return;
            }

            if (e.Key == Key.Add)
            {
                e.Handled = true;
                if (_dangXuLy) return;

                if (CoDuLieuDangNhap())
                {
                    BtnLuu_Click(btnLuu, new RoutedEventArgs());
                }
                else
                {
                    DatLaiForm();
                    txtKetQua.Text = "Sẵn sàng nhập dòng #" + (_ds.Count + 1) + ".";
                }
                return;
            }

            if (e.Key == Key.Escape)
            {
                if (_dangSua != null || CoDuLieuDangNhap())
                {
                    e.Handled = true;
                    DatLaiForm();
                    txtKetQua.Text = "Đã chuyển sang nhập mới dòng #" + (_ds.Count + 1) + ".";
                }
            }
        }

        private bool CoDuLieuDangNhap()
        {
            return !string.IsNullOrWhiteSpace(txtSoKyHieu.Text)
                || !string.IsNullOrWhiteSpace(txtTenVanBan.Text)
                || !string.IsNullOrWhiteSpace(txtTrichYeu.Text)
                || !string.IsNullOrWhiteSpace(txtCoQuan.Text)
                || !string.IsNullOrWhiteSpace(txtTacGia.Text)
                || !string.IsNullOrWhiteSpace(txtGhiChu.Text)
                || !string.IsNullOrWhiteSpace(txtSoTrang.Text)
                || dpNgayVanBan.SelectedDate.HasValue
                || cboLoaiBan.SelectedIndex >= 0
                || cboTinhTrang.SelectedIndex >= 0
                || _dsTheFilePdf.Count > 0;
        }

        private void CapNhatChiBaoViTri()
        {
            if (txtViTriNhap == null || bdViTriNhap == null) return;

            if (_dangSua == null)
            {
                int dongTiep = _ds.Count + 1;
                txtViTriNhap.Text = _ds.Count == 0
                    ? "Đang nhập mới · Dòng #1"
                    : "Đang nhập mới · Dòng #" + dongTiep + " (đã có " + _ds.Count + ")";
                bdViTriNhap.Background = BrushHex("#DBEAFE");
                bdViTriNhap.BorderBrush = BrushHex("#93C5FD");
                txtViTriNhap.Foreground = BrushHex("#1D4ED8");
            }
            else
            {
                txtViTriNhap.Text = "Đang sửa · Dòng #" + _dangSua.Stt + " / " + _ds.Count;
                bdViTriNhap.Background = BrushHex("#FEF3C7");
                bdViTriNhap.BorderBrush = BrushHex("#FCD34D");
                txtViTriNhap.Foreground = BrushHex("#B45309");
            }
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
            CapNhatChiBaoViTri();
        }

        private void SoNguyen_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            NhapLieu.ChiNhapSo(sender, e);
        }

        private void BtnMoNhapExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;
            bdNhapExcel.Visibility = bdNhapExcel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void BtnDongExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;
            bdNhapExcel.Visibility = Visibility.Collapsed;
        }

        private void BtnChonExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            string? path = ExcelVanBanService.ChonFileExcel();
            if (string.IsNullOrWhiteSpace(path)) return;

            _duongDanExcelChon = path;
            _ketQuaExcel = null;
            txtFileExcel.Text = path;
            dgXemTruocExcel.ItemsSource = null;
            txtTrongExcel.Visibility = Visibility.Visible;
            btnKiemTraExcel.IsEnabled = true;
            btnNhapKhauExcel.IsEnabled = false;
            DatTrangThaiExcel("Đã chọn file · Bấm 'Kiểm tra file' để xem trước", "#EFF6FF", "#93C5FD", "#1D4ED8");
        }

        private async void BtnKiemTraExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;
            if (string.IsNullOrWhiteSpace(_duongDanExcelChon))
            {
                ThongBao.CanhBao("Vui lòng chọn file Excel trước.");
                return;
            }

            if (!ExcelVanBanService.KiemTraTenFileTrungSoHoSo(_duongDanExcelChon, _soHoSoHienTai))
            {
                _ketQuaExcel = null;
                dgXemTruocExcel.ItemsSource = null;
                txtTrongExcel.Visibility = Visibility.Visible;
                btnNhapKhauExcel.IsEnabled = false;
                DatTrangThaiExcel("Tên file Excel không trùng với số hồ sơ.", "#FEF2F2", "#FCA5A5", "#B91C1C");
                ThongBao.CanhBao("Kiểm tra lại tên file excel cần import!Tên file excel phải trùng với số hồ sơ");
                return;
            }

            string duongDan = _duongDanExcelChon;
            _dangXuLy = true;
            btnChonExcel.IsEnabled = false;
            btnKiemTraExcel.IsEnabled = false;
            btnNhapKhauExcel.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;

            try
            {
                KetQuaKiemTraExcel kq = await Task.Run(() => ExcelVanBanService.KiemTraVaDocFile(duongDan));
                _ketQuaExcel = kq;

                dgXemTruocExcel.ItemsSource = kq.DanhSach;
                txtTrongExcel.Visibility = kq.TongDong == 0 ? Visibility.Visible : Visibility.Collapsed;

                if (!kq.DungMau)
                {
                    DatTrangThaiExcel(kq.ThongBao, "#FEF2F2", "#FCA5A5", "#B91C1C");
                    ThongBao.CanhBao(kq.ThongBao, "Sai mẫu Excel");
                }
                else if (kq.TongDong == 0)
                {
                    DatTrangThaiExcel(kq.ThongBao, "#FEF3C7", "#FCD34D", "#B45309");
                }
                else if (kq.SoDongLoi > 0)
                {
                    DatTrangThaiExcel(kq.ThongBao, "#FEF3C7", "#FCD34D", "#B45309");
                    btnNhapKhauExcel.IsEnabled = kq.SoDongHopLe > 0;
                }
                else
                {
                    DatTrangThaiExcel(kq.ThongBao, "#DCFCE7", "#86EFAC", "#15803D");
                    btnNhapKhauExcel.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                DatTrangThaiExcel("Lỗi kiểm tra file Excel.", "#FEF2F2", "#FCA5A5", "#B91C1C");
                ThongBao.BaoLoi("Không kiểm tra được file Excel.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnChonExcel.IsEnabled = true;
                btnKiemTraExcel.IsEnabled = !string.IsNullOrWhiteSpace(_duongDanExcelChon);
                _dangXuLy = false;
            }
        }

        private async void BtnNhapKhauExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;
            if (IdHoSo <= 0)
            {
                ThongBao.CanhBao("Chưa xác định hồ sơ cần nhập khẩu.");
                return;
            }

            if (_ketQuaExcel == null || !_ketQuaExcel.DungMau || _ketQuaExcel.SoDongHopLe == 0)
            {
                ThongBao.CanhBao("Vui lòng kiểm tra file hợp lệ trước khi nhập khẩu.");
                return;
            }

            if (!ExcelVanBanService.KiemTraTenFileTrungSoHoSo(_ketQuaExcel.DuongDanFile, _soHoSoHienTai))
            {
                ThongBao.CanhBao("Kiểm tra lại tên file excel cần import!Tên file excel phải trùng với số hồ sơ");
                return;
            }

            string thongDiep = _ketQuaExcel.SoDongLoi > 0
                ? $"Xác nhận nhập khẩu {_ketQuaExcel.SoDongHopLe} dòng hợp lệ vào hồ sơ?\n({_ketQuaExcel.SoDongLoi} dòng lỗi sẽ được bỏ qua)."
                : $"Xác nhận nhập khẩu {_ketQuaExcel.SoDongHopLe} văn bản từ Excel vào hồ sơ?";

            if (!ThongBao.XacNhan(thongDiep, "Xác nhận nhập khẩu Excel", macDinh: MessageBoxResult.Yes))
                return;

            _dangXuLy = true;
            btnChonExcel.IsEnabled = false;
            btnKiemTraExcel.IsEnabled = false;
            btnNhapKhauExcel.IsEnabled = false;
            btnDongExcel.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;

            try
            {
                int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
                List<HoSoChiTietItem> daLuu = await _excelService.NhapKhauAsync(IdHoSo, _ketQuaExcel.DanhSach, idUserThaoTac);

                foreach (HoSoChiTietItem item in daLuu)
                    _ds.Add(item);

                HasChanges = true;
                DanhSoThuTu();

                if (daLuu.Count > 0)
                {
                    dgChiTiet.UpdateLayout();
                    dgChiTiet.ScrollIntoView(daLuu[daLuu.Count - 1]);
                }

                txtKetQua.Text = $"Đã nhập khẩu {daLuu.Count} văn bản từ Excel.";
                bdNhapExcel.Visibility = Visibility.Collapsed;
                _ketQuaExcel = null;
                dgXemTruocExcel.ItemsSource = null;
                txtTrongExcel.Visibility = Visibility.Visible;
                txtFileExcel.Clear();
                _duongDanExcelChon = null;
                DatTrangThaiExcel("Chưa chọn file Excel", "#F1F5F9", "#CBD5E1", "#475569");
                ThongBao.ThongTin($"Đã nhập khẩu thành công {daLuu.Count} văn bản vào danh sách.");
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Nhập khẩu Excel thất bại. Chưa có dòng nào được lưu.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnChonExcel.IsEnabled = true;
                btnKiemTraExcel.IsEnabled = !string.IsNullOrWhiteSpace(_duongDanExcelChon);
                btnNhapKhauExcel.IsEnabled = _ketQuaExcel != null && _ketQuaExcel.DungMau && _ketQuaExcel.SoDongHopLe > 0;
                btnDongExcel.IsEnabled = true;
                _dangXuLy = false;
            }
        }

        private void DatTrangThaiExcel(string noiDung, string mauNen, string mauVien, string mauChu)
        {
            txtTrangThaiExcel.Text = noiDung;
            bdTrangThaiExcel.Background = BrushHex(mauNen);
            bdTrangThaiExcel.BorderBrush = BrushHex(mauVien);
            txtTrangThaiExcel.Foreground = BrushHex(mauChu);
        }

        private async void BtnXuatExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLy) return;

            if (_ds.Count == 0)
            {
                ThongBao.CanhBao("Chưa có văn bản nào trong mục lục để xuất.");
                return;
            }

            string maTen = string.IsNullOrWhiteSpace(_soHoSoHienTai)
                ? IdHoSo.ToString(CultureInfo.InvariantCulture)
                : _soHoSoHienTai.Trim();
            string tenMacDinh = "MucLucHoSo_" + maTen + "_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".xlsx";

            string? duongDan = ExcelVanBanService.ChonNoiLuuExcel(tenMacDinh);
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            List<HoSoChiTietItem> banSao = _ds.ToList();
            string nguoiTao = PhienDangNhap.HoTenHienThi;
            DateTime ngayXuat = DateTime.Now;

            _dangXuLy = true;
            btnXuatExcel.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                await Task.Run(() => ExcelVanBanService.XuatMucLucExcel(duongDan, banSao, nguoiTao, ngayXuat));
                txtKetQua.Text = $"Đã xuất {banSao.Count} văn bản ra Excel.";

                if (ThongBao.XacNhan($"Đã xuất thành công {banSao.Count} văn bản ra file Excel.\nBạn có muốn mở file vừa xuất không?", "Xuất Excel thành công", macDinh: MessageBoxResult.Yes))
                {
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(duongDan) { UseShellExecute = true });
                    }
                    catch (Exception exMo)
                    {
                        ThongBao.BaoLoi("Đã xuất file nhưng không mở được tự động.", exMo);
                    }
                }
            }
            catch (System.IO.IOException exIo)
            {
                ThongBao.CanhBao("Không ghi được file Excel (file có thể đang được mở bởi chương trình khác).\n" + exIo.Message, "Không thể ghi file");
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Xuất mục lục ra Excel thất bại.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnXuatExcel.IsEnabled = true;
                _dangXuLy = false;
            }
        }
    }
}