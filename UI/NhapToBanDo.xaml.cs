using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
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

        private sealed class TheFileBanDoItem
        {
            public int? IdFileDaLuu { get; set; }
            public string DuongDanTam { get; set; } = string.Empty;
            public string FileLocation { get; set; } = string.Empty;
            public string TenFile { get; set; } = string.Empty;
            public string LoaiNhan { get; set; } = "FILE";

            public bool LaFileMoi => !IdFileDaLuu.HasValue;

            public string TenHienThi => TenFile;

            public string ChuThich => LaFileMoi
                ? TenFile + " (" + LoaiNhan + ")\nMới chọn (bấm Lưu file theo STT hoặc bấm + Thêm / Cập nhật)\n" + DuongDanTam
                : TenFile + " (" + LoaiNhan + ")\nĐã lưu trên hệ thống (bấm tên để mở, bấm × để gỡ khi cập nhật)";
        }

        private readonly HoSoFileService _fileService = new HoSoFileService();
        private readonly ExcelBanDoService _excelService = new ExcelBanDoService();
        private readonly ObservableCollection<TheFileBanDoItem> _dsTheFile = new ObservableCollection<TheFileBanDoItem>();
        private readonly List<int> _dsIdFileCanGo = new List<int>();
        private List<DanhMucItem> _dsTyLe = new List<DanhMucItem>();
        private List<ToBanDoRow> _dsHienTai = new List<ToBanDoRow>();
        private string? _duongDanExcelChon;
        private KetQuaKiemTraExcelBanDo? _ketQuaExcel;
        private int? _idToDangSua;
        private ToBanDoRow _rowDangSua;
        private bool _dangDatLai;
        private bool _dangXuLyFile;

        public sealed class DongHienThi
        {
            public ToBanDoRow Goc { get; set; }
            public int Stt { get { return Goc.Stt; } }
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
            public string ChuThichDanhSachFile { get { return Goc.CoFile ? Goc.ChuThichDanhSachFile : "Chưa có file"; } }
            public string FileLocation { get { return Goc.FileLocation; } }
        }

        public NhapToBanDo()
        {
            InitializeComponent();
            icDanhSachFileDgn.ItemsSource = _dsTheFile;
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
                _dsTyLe = tTyLe.Result ?? new List<DanhMucItem>();
                GiaoDien.Nap(cboTyLe, _dsTyLe);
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
            _dsHienTai = kq.DanhSach;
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
            if (_dangDatLai || _dangXuLyFile) return;
            var dong = dgChiTietBD.SelectedItem as DongHienThi;
            if (dong != null) BatDauSua(dong.Goc);
            else if (_idToDangSua.HasValue) BatDauThem(true);
        }

        private void BatDauThem(bool giuGiaTri)
        {
            _idToDangSua = null;
            _rowDangSua = null;
            _dsTheFile.Clear();
            _dsIdFileCanGo.Clear();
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
            _dsIdFileCanGo.Clear();
            NapDanhSachTheTuDongDangSua();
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

        private void NapDanhSachTheTuDongDangSua()
        {
            _dsTheFile.Clear();
            if (_rowDangSua == null) return;

            if (_rowDangSua.DanhSachFile.Count > 0)
            {
                foreach (FileDinhKem f in _rowDangSua.DanhSachFile)
                {
                    _dsTheFile.Add(new TheFileBanDoItem
                    {
                        IdFileDaLuu = f.IdFile,
                        FileLocation = f.Location,
                        TenFile = f.TenHienThi,
                        LoaiNhan = LayNhanLoaiFile(f.TenHienThi ?? f.Location)
                    });
                }
            }
            else if (_rowDangSua.CoFile && _rowDangSua.IdFile.HasValue)
            {
                _dsTheFile.Add(new TheFileBanDoItem
                {
                    IdFileDaLuu = _rowDangSua.IdFile.Value,
                    FileLocation = _rowDangSua.FileLocation,
                    TenFile = _rowDangSua.TenFileHienThi,
                    LoaiNhan = LayNhanLoaiFile(_rowDangSua.TenFileHienThi ?? _rowDangSua.FileLocation)
                });
            }
        }

        private void CapNhatHienThiFileForm()
        {
            int tong = _dsTheFile.Count;
            int soMoi = _dsTheFile.Count(f => f.LaFileMoi);
            int soDaLuu = tong - soMoi;
            int soSeGo = _dsIdFileCanGo.Count;

            svDanhSachFileDgn.Visibility = tong > 0 ? Visibility.Visible : Visibility.Collapsed;

            if (tong > 0)
            {
                bdFileCard.Tag = soMoi > 0 ? "DaChon" : "DaCoFile";
                bool coPdf = _dsTheFile.Any(f => f.LoaiNhan == "PDF");
                bool coDgn = _dsTheFile.Any(f => f.LoaiNhan == "DGN");
                tbFileBadge.Text = (coPdf && coDgn) ? "2 LOẠI" : (coPdf ? "PDF" : (coDgn ? "DGN" : "FILE"));

                txtFileDgn.Text = tong == 1
                    ? _dsTheFile[0].TenFile
                    : "Đã chọn " + tong + " file bản đồ";

                string moTa;
                if (soMoi > 0 && soDaLuu > 0)
                    moTa = soDaLuu + " đã lưu · " + soMoi + " file mới (bấm Lưu file theo STT hoặc bấm × để bỏ)";
                else if (soMoi > 0)
                    moTa = soMoi + " file mới · bấm Lưu file theo STT hoặc bấm " + (_idToDangSua.HasValue ? "Cập nhật" : "+ Thêm");
                else
                    moTa = soDaLuu + " file đã lưu trên hệ thống (bấm tên để mở, bấm × để gỡ)";

                if (soSeGo > 0)
                    moTa += " · sẽ gỡ " + soSeGo + " file";

                txtFileDgnPhu.Text = moTa;
                return;
            }

            if (soSeGo > 0)
            {
                bdFileCard.Tag = "SeGo";
                tbFileBadge.Text = "FILE";
                txtFileDgn.Text = "Sẽ gỡ " + soSeGo + " file đã đính kèm";
                txtFileDgnPhu.Text = "Thay đổi sẽ áp dụng khi bấm Cập nhật (hoặc bấm Hoàn tác)";
                return;
            }

            bdFileCard.Tag = "Trong";
            tbFileBadge.Text = "FILE";
            txtFileDgn.Text = "Chưa chọn file (DGN / PDF)";
            txtFileDgnPhu.Text = "Kéo thả nhiều file .dgn hoặc .pdf vào thẻ này hoặc bấm Chọn file";
        }

        private static string LayNhanLoaiFile(string? duongDanHoacTen)
        {
            if (string.IsNullOrWhiteSpace(duongDanHoacTen)) return "FILE";
            string ext = Path.GetExtension(duongDanHoacTen);
            if (string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase)) return "PDF";
            if (string.Equals(ext, ".dgn", StringComparison.OrdinalIgnoreCase)) return "DGN";
            return "FILE";
        }

        private void ThemNhieuFileTam(IEnumerable<string> duongDans)
        {
            foreach (string duongDan in duongDans)
            {
                if (string.IsNullOrWhiteSpace(duongDan)) continue;
                bool daCo = _dsTheFile.Any(f =>
                    f.LaFileMoi && string.Equals(f.DuongDanTam, duongDan, StringComparison.OrdinalIgnoreCase));
                if (daCo) continue;

                _dsTheFile.Add(new TheFileBanDoItem
                {
                    DuongDanTam = duongDan,
                    TenFile = Path.GetFileName(duongDan),
                    LoaiNhan = LayNhanLoaiFile(duongDan)
                });
            }
            CapNhatHienThiFileForm();
        }

        private void BdFileCard_DragOver(object sender, System.Windows.DragEventArgs e)
        {
            if (!_dangXuLyFile && e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                e.Effects = System.Windows.DragDropEffects.Copy;
            else
                e.Effects = System.Windows.DragDropEffects.None;
            e.Handled = true;
        }

        private void BdFileCard_Drop(object sender, System.Windows.DragEventArgs e)
        {
            e.Handled = true;
            if (_dangXuLyFile || !e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop)) return;
            var files = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            var hopLe = new List<string>();
            var loi = new List<string>();
            foreach (string duongDan in files)
            {
                try
                {
                    HoSoFileService.KiemTraDgn(duongDan);
                    hopLe.Add(duongDan);
                }
                catch (Exception ex)
                {
                    loi.Add(Path.GetFileName(duongDan) + ": " + ex.Message);
                }
            }

            if (loi.Count > 0)
            {
                ThongBao.CanhBao(
                    "Một số file không hợp lệ đã bị bỏ qua:\n- " + string.Join("\n- ", loi),
                    "File không hợp lệ");
            }

            if (hopLe.Count > 0)
                ThemNhieuFileTam(hopLe);
        }

        private void BtnChonFileDgn_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            List<string> dsChon = HoSoFileService.ChonNhieuTepDgn("Chọn tệp bản đồ (DGN / PDF — chọn được nhiều file)");
            if (dsChon.Count == 0) return;
            ThemNhieuFileTam(dsChon);
        }

        private void BtnMoTheFileDgn_Click(object sender, RoutedEventArgs e)
        {
            var the = ((FrameworkElement)sender).DataContext as TheFileBanDoItem;
            if (the == null) return;

            if (the.LaFileMoi)
                HoSoFileService.MoAnToan(null, the.DuongDanTam);
            else
                HoSoFileService.MoAnToan(the.FileLocation);
        }

        private void BtnBoTheFileDgn_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            var the = ((FrameworkElement)sender).DataContext as TheFileBanDoItem;
            if (the == null) return;

            if (!the.LaFileMoi && the.IdFileDaLuu.HasValue && !_dsIdFileCanGo.Contains(the.IdFileDaLuu.Value))
                _dsIdFileCanGo.Add(the.IdFileDaLuu.Value);

            _dsTheFile.Remove(the);
            CapNhatHienThiFileForm();
        }

        public static bool ThuLayToSoTuTenFileDgn(string? tenFile, out int toSo)
        {
            toSo = 0;
            if (string.IsNullOrWhiteSpace(tenFile)) return false;

            string ext = Path.GetExtension(tenFile);
            if (!string.Equals(ext, ".dgn", StringComparison.OrdinalIgnoreCase)) return false;

            string tenKhongDuoi = Path.GetFileNameWithoutExtension(tenFile).Trim();
            if (tenKhongDuoi.Length < 3 || !tenKhongDuoi.StartsWith("dc", StringComparison.OrdinalIgnoreCase))
                return false;

            string phanSo = tenKhongDuoi.Substring(2);
            foreach (char c in phanSo)
            {
                if (c < '0' || c > '9') return false;
            }

            return int.TryParse(phanSo, NumberStyles.None, CultureInfo.InvariantCulture, out toSo) && toSo > 0;
        }

        private static bool KhopToSo(ToBanDoRow row, int toSoCanTim)
        {
            if (row == null || row.Id <= 0 || string.IsNullOrWhiteSpace(row.ToSo)) return false;
            return int.TryParse(row.ToSo.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int toSoDong)
                && toSoDong == toSoCanTim;
        }

        private async void BtnLuuFileDgn_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;

            if (IdHoSoBD <= 0)
            {
                ThongBao.CanhBao("Chưa xác định hồ sơ bản đồ cần lưu file.");
                return;
            }

            List<TheFileBanDoItem> dsMoi = _dsTheFile
                .Where(f => f.LaFileMoi && !string.IsNullOrWhiteSpace(f.DuongDanTam))
                .ToList();

            if (dsMoi.Count == 0)
            {
                ThongBao.CanhBao("Chưa có file mới nào để lưu.");
                return;
            }

            if (_dsHienTai.Count == 0)
            {
                ThongBao.CanhBao("Danh sách tờ bản đồ đang trống, chưa có dòng tương ứng để lưu file.");
                return;
            }

            var dsKhop = new List<(TheFileBanDoItem The, ToBanDoRow Dong)>();
            var dsKhongKhop = new List<TheFileBanDoItem>();

            foreach (TheFileBanDoItem the in dsMoi)
            {
                string ext = Path.GetExtension(the.TenFile);
                if (string.Equals(ext, ".dgn", StringComparison.OrdinalIgnoreCase))
                {
                    if (ThuLayToSoTuTenFileDgn(the.TenFile, out int toSoFile))
                    {
                        ToBanDoRow? dong = _dsHienTai.FirstOrDefault(d => KhopToSo(d, toSoFile));
                        if (dong != null)
                        {
                            dsKhop.Add((the, dong));
                            continue;
                        }
                    }
                    dsKhongKhop.Add(the);
                    continue;
                }

                if (NhapVanBanHoSo.ThuLaySttTuTenFilePdf(the.TenFile, out int sttFile))
                {
                    ToBanDoRow? dong = _dsHienTai.FirstOrDefault(d => d.Stt == sttFile && d.Id > 0);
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
                    "Không có file nào khớp với danh sách hiển thị:\n- " + dsTenLoi +
                    "\n\nQuy tắc đặt tên:\n- File DGN: dc<Tờ số>.dgn hoặc DC<Tờ số>.dgn (VD: dc4.dgn ứng với Tờ số 4)\n- File PDF: <STT>.pdf (VD: 1.pdf ứng với STT 1).",
                    "Tên file không khớp");
                return;
            }

            var nhomTheoDong = dsKhop
                .OrderBy(x => x.Dong.Stt)
                .GroupBy(x => x.Dong)
                .ToList();

            int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
            int soFileDaLuu = 0;
            var dongDaLuu = new List<string>();
            var loiLuu = new List<string>();

            _dangXuLyFile = true;
            btnLuuFileDgn.IsEnabled = false;
            btnThemTo.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                foreach (var nhom in nhomTheoDong)
                {
                    ToBanDoRow dong = nhom.Key;
                    List<TheFileBanDoItem> filesCuaDong = nhom.Select(x => x.The).ToList();
                    List<string> dsDuongDan = filesCuaDong.Select(f => f.DuongDanTam).ToList();

                    try
                    {
                        List<FileDinhKem> dsDaLuu = await _fileService.ThemNhieuFileBanDoAsync(
                            dong.Id, IdHoSoBD, dsDuongDan, idUserThaoTac);

                        DaThayDoi = true;
                        dong.ThemNhieuFileVaoDanhSach(dsDaLuu);
                        soFileDaLuu += dsDaLuu.Count;
                        dongDaLuu.Add("Tờ " + dong.ToSo + " (STT " + dong.Stt + ")");

                        foreach (TheFileBanDoItem theDaLuu in filesCuaDong)
                            _dsTheFile.Remove(theDaLuu);

                        if (_idToDangSua.HasValue && _idToDangSua.Value == dong.Id)
                        {
                            foreach (FileDinhKem f in dsDaLuu)
                            {
                                _dsTheFile.Add(new TheFileBanDoItem
                                {
                                    IdFileDaLuu = f.IdFile,
                                    FileLocation = f.Location,
                                    TenFile = f.TenHienThi,
                                    LoaiNhan = LayNhanLoaiFile(f.TenHienThi ?? f.Location)
                                });
                            }
                        }
                    }
                    catch (Exception exDong)
                    {
                        loiLuu.Add("Tờ " + dong.ToSo + " (STT " + dong.Stt + "): " + exDong.Message);
                    }
                }

                dgChiTietBD.Items.Refresh();
                CapNhatHienThiFileForm();

                string ketQua = soFileDaLuu > 0
                    ? "Đã lưu " + soFileDaLuu + " file vào: " + string.Join(", ", dongDaLuu) + "."
                    : "Chưa lưu được file nào.";

                var chiTietThongBao = new List<string> { ketQua };
                if (dsKhongKhop.Count > 0)
                {
                    chiTietThongBao.Add(
                        "Không lưu " + dsKhongKhop.Count + " file do tên không khớp (DGN theo dc<Tờ số>.dgn, PDF theo <STT>.pdf):\n- " +
                        string.Join("\n- ", dsKhongKhop.Select(f => f.TenFile)));
                }
                if (loiLuu.Count > 0)
                {
                    chiTietThongBao.Add("Lỗi khi lưu:\n- " + string.Join("\n- ", loiLuu));
                }

                if (dsKhongKhop.Count > 0 || loiLuu.Count > 0)
                    ThongBao.CanhBao(string.Join("\n\n", chiTietThongBao), "Kết quả lưu file");
                else
                    ThongBao.ThongTin(ketQua, "Lưu file thành công");
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnThemTo.IsEnabled = true;
                _dangXuLyFile = false;
                btnLuuFileDgn.ClearValue(IsEnabledProperty);
            }
        }

        private void BtnMoFileDgnForm_Click(object sender, RoutedEventArgs e)
        {
            if (_dsTheFile.Count == 0) return;

            if (_dsTheFile.Count == 1)
            {
                var duyNhat = _dsTheFile[0];
                if (duyNhat.LaFileMoi)
                    HoSoFileService.MoAnToan(null, duyNhat.DuongDanTam);
                else
                    HoSoFileService.MoAnToan(duyNhat.FileLocation);
                return;
            }

            var menu = new ContextMenu();
            foreach (TheFileBanDoItem f in _dsTheFile)
            {
                TheFileBanDoItem muc = f;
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
            menu.PlacementTarget = btnMoFileDgnForm;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void BtnGoFileDgnForm_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;

            if (_dsTheFile.Count > 0)
            {
                foreach (var f in _dsTheFile)
                {
                    if (!f.LaFileMoi && f.IdFileDaLuu.HasValue && !_dsIdFileCanGo.Contains(f.IdFileDaLuu.Value))
                        _dsIdFileCanGo.Add(f.IdFileDaLuu.Value);
                }
                _dsTheFile.Clear();
                CapNhatHienThiFileForm();
                return;
            }

            if (_rowDangSua != null && _dsIdFileCanGo.Count > 0)
            {
                _dsIdFileCanGo.Clear();
                NapDanhSachTheTuDongDangSua();
                CapNhatHienThiFileForm();
            }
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
            if (_dangXuLyFile) return;
            if (Service == null || IdHoSoBD <= 0)
            {
                ThongBao.CanhBao("Chưa mở hồ sơ bản đồ nào.");
                return;
            }

            ToBanDoItem item = DocForm();
            if (item == null) return;

            List<string> dsFileMoi = _dsTheFile
                .Where(f => f.LaFileMoi && !string.IsNullOrWhiteSpace(f.DuongDanTam))
                .Select(f => f.DuongDanTam)
                .ToList();
            List<int> dsIdGo = _dsIdFileCanGo.ToList();

            _dangXuLyFile = true;
            btnThemTo.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                bool themMoi = !_idToDangSua.HasValue;
                int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
                if (themMoi)
                {
                    await Service.ThemToKemNhieuFileAsync(IdHoSoBD, item, dsFileMoi, idUserThaoTac);
                }
                else
                {
                    await Service.CapNhatToKemNhieuFileAsync(_idToDangSua.Value, IdHoSoBD, item, dsFileMoi, dsIdGo, idUserThaoTac);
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
                _dangXuLyFile = false;
            }
        }

        private void BtnXemFileDgn_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null || !dong.CoFile) return;
            if (dong.Goc.DanhSachFile.Count > 0)
                HoSoFileService.MoTheoDanhSach(sender as FrameworkElement, dong.Goc.DanhSachFile);
            else
                HoSoFileService.MoAnToan(dong.FileLocation);
        }

        private async void BtnGanHoacDoiFileDgn_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (_dangXuLyFile) return;
            var dong = ((FrameworkElement)sender).DataContext as DongHienThi;
            if (dong == null || dong.Id <= 0) return;

            List<string> dsChon = HoSoFileService.ChonNhieuTepDgn("Chọn tệp bản đồ DGN / PDF cho tờ số " + dong.ToSo + " (chọn được nhiều file)");
            if (dsChon.Count == 0) return;

            _dangXuLyFile = true;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
            try
            {
                List<FileDinhKem> dsDaLuu = await _fileService.ThemNhieuFileBanDoAsync(
                    dong.Id, IdHoSoBD, dsChon, IdUser ?? PhienDangNhap.IdUser);
                dong.Goc.ThemNhieuFileVaoDanhSach(dsDaLuu);
                DaThayDoi = true;
                dgChiTietBD.Items.Refresh();
                if (_idToDangSua == dong.Id)
                {
                    foreach (FileDinhKem f in dsDaLuu)
                    {
                        _dsTheFile.Add(new TheFileBanDoItem
                        {
                            IdFileDaLuu = f.IdFile,
                            FileLocation = f.Location,
                            TenFile = f.TenHienThi,
                            LoaiNhan = LayNhanLoaiFile(f.TenHienThi ?? f.Location)
                        });
                    }
                    CapNhatHienThiFileForm();
                }
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không đính kèm được file bản đồ.", ex);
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

            if (!ThongBao.XacNhan("Gỡ file \"" + dong.TenFileHienThi + "\" khỏi tờ số " + dong.ToSo + "?", "Xác nhận gỡ file"))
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
                ThongBao.BaoLoi("Không gỡ được file bản đồ.", ex);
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
            if (_dangXuLyFile) return;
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

        #region Nhập / Xuất Excel

        private void BtnMoNhapExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            bdNhapExcel.Visibility = bdNhapExcel.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void BtnDongExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            bdNhapExcel.Visibility = Visibility.Collapsed;
        }

        private void BtnChonExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;

            string? path = ExcelBanDoService.ChonFileExcel();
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
            if (_dangXuLyFile) return;
            if (string.IsNullOrWhiteSpace(_duongDanExcelChon))
            {
                ThongBao.CanhBao("Vui lòng chọn file Excel trước.");
                return;
            }

            string duongDan = _duongDanExcelChon;
            List<DanhMucItem> dsTyLe = _dsTyLe.ToList();

            _dangXuLyFile = true;
            btnChonExcel.IsEnabled = false;
            btnKiemTraExcel.IsEnabled = false;
            btnNhapKhauExcel.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                KetQuaKiemTraExcelBanDo kq = await Task.Run(() => ExcelBanDoService.KiemTraVaDocFile(duongDan, dsTyLe));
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
                _dangXuLyFile = false;
            }
        }

        private async void BtnNhapKhauExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;
            if (IdHoSoBD <= 0)
            {
                ThongBao.CanhBao("Chưa xác định hồ sơ bản đồ cần nhập khẩu.");
                return;
            }

            if (_ketQuaExcel == null || !_ketQuaExcel.DungMau || _ketQuaExcel.SoDongHopLe == 0)
            {
                ThongBao.CanhBao("Vui lòng kiểm tra file hợp lệ trước khi nhập khẩu.");
                return;
            }

            string thongDiep = _ketQuaExcel.SoDongLoi > 0
                ? $"Xác nhận nhập khẩu {_ketQuaExcel.SoDongHopLe} dòng hợp lệ vào hồ sơ bản đồ?\n({_ketQuaExcel.SoDongLoi} dòng lỗi sẽ được bỏ qua)."
                : $"Xác nhận nhập khẩu {_ketQuaExcel.SoDongHopLe} tờ bản đồ từ Excel vào hồ sơ?";

            if (!ThongBao.XacNhan(thongDiep, "Xác nhận nhập khẩu Excel", macDinh: MessageBoxResult.Yes))
                return;

            _dangXuLyFile = true;
            btnChonExcel.IsEnabled = false;
            btnKiemTraExcel.IsEnabled = false;
            btnNhapKhauExcel.IsEnabled = false;
            btnDongExcel.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                int? idUserThaoTac = IdUser ?? PhienDangNhap.IdUser;
                int soDaLuu = await _excelService.NhapKhauAsync(IdHoSoBD, _ketQuaExcel.DanhSach, idUserThaoTac);
                DaThayDoi = true;
                await TaiDanhSachAsync();

                bdNhapExcel.Visibility = Visibility.Collapsed;
                _ketQuaExcel = null;
                dgXemTruocExcel.ItemsSource = null;
                txtTrongExcel.Visibility = Visibility.Visible;
                txtFileExcel.Clear();
                _duongDanExcelChon = null;
                DatTrangThaiExcel("Chưa chọn file Excel", "#F1F5F9", "#CBD5E1", "#475569");
                ThongBao.ThongTin($"Đã nhập khẩu thành công {soDaLuu} tờ bản đồ vào danh mục.");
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
                _dangXuLyFile = false;
            }
        }

        private async void BtnXuatExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_dangXuLyFile) return;

            if (_dsHienTai.Count == 0)
            {
                ThongBao.CanhBao("Chưa có tờ bản đồ nào trong danh mục để xuất.");
                return;
            }

            string tenMacDinh = "DanhMucBanDo_" + IdHoSoBD + "_" + DateTime.Now.ToString("yyyyMMdd") + ".xlsx";
            string? duongDan = ExcelBanDoService.ChonNoiLuuExcel(tenMacDinh);
            if (string.IsNullOrWhiteSpace(duongDan)) return;

            List<ToBanDoRow> banSao = _dsHienTai.ToList();
            List<DanhMucItem> dsTyLe = _dsTyLe.ToList();
            string nguoiTao = PhienDangNhap.HoTenHienThi;
            DateTime ngayXuat = DateTime.Now;

            _dangXuLyFile = true;
            btnXuatExcel.IsEnabled = false;
            Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;

            try
            {
                await Task.Run(() => ExcelBanDoService.XuatDanhMucExcel(duongDan, banSao, dsTyLe, nguoiTao, ngayXuat));

                if (ThongBao.XacNhan($"Đã xuất thành công {banSao.Count} tờ bản đồ ra file Excel.\nBạn có muốn mở file vừa xuất không?", "Xuất Excel thành công", macDinh: MessageBoxResult.Yes))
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
            catch (IOException exIo)
            {
                ThongBao.CanhBao("Không ghi được file Excel (file có thể đang được mở bởi chương trình khác).\n" + exIo.Message, "Không thể ghi file");
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Xuất danh mục bản đồ ra Excel thất bại.", ex);
            }
            finally
            {
                Mouse.OverrideCursor = null;
                btnXuatExcel.IsEnabled = true;
                _dangXuLyFile = false;
            }
        }

        private void DatTrangThaiExcel(string noiDung, string mauNen, string mauVien, string mauChu)
        {
            txtTrangThaiExcel.Text = noiDung;
            bdTrangThaiExcel.Background = BrushHex(mauNen);
            bdTrangThaiExcel.BorderBrush = BrushHex(mauVien);
            txtTrangThaiExcel.Foreground = BrushHex(mauChu);
        }

        private static System.Windows.Media.SolidColorBrush BrushHex(string hex)
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
            var brush = new System.Windows.Media.SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        #endregion
    }
}