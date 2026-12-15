#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DocumentFormat.OpenXml.Office2010.Excel;
using Microsoft.Data.SqlClient;
using static UI.TraCuuMuonTra;

using Button = System.Windows.Controls.Button;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

namespace UI
{
    public partial class SoDoKho : UserControl
    {
        #region Trường dữ liệu

        private readonly SoDoKhoService _service = new SoDoKhoService();

        private List<DonViItem> _dsDonVi = new List<DonViItem>();
        private List<DanhMucItem> _dsLinhVuc = new List<DanhMucItem>();

        private List<KhoSoDoItem> _dsKho = new List<KhoSoDoItem>();
        private List<KeSoDoItem> _dsKe = new List<KeSoDoItem>();
        private List<NganSoDoItem> _dsNgan = new List<NganSoDoItem>();
        private List<HopSoDoItem> _dsHop = new List<HopSoDoItem>();
        private List<HoSoTrongHopItem> _dsHoSo = new List<HoSoTrongHopItem>();

        private KhoSoDoItem? _khoChon;
        private KeSoDoItem? _keChon;
        private NganSoDoItem? _nganChon;
        private HopSoDoItem? _hopChon;

        private bool _daKhoiTao;
        private int _dangTaiDem;
        private CancellationTokenSource? _cts;
        private CancellationTokenSource? _cayCts;
        private int _cayPhienBan;
        private int? _cayIdLinhVuc;
        private string? _cayTrangThai;
        private List<CayNodeItem> _cayGoc = new List<CayNodeItem>();
        private readonly ObservableCollection<CayNodeItem> _dsCayHienThi = new ObservableCollection<CayNodeItem>();

        private string? _cacheKhoKey;
        private string? _cacheCayKey;
        private string? _cacheBangKey;

        #endregion

        #region Khởi tạo & Nạp bộ lọc

        public SoDoKho()
        {
            InitializeComponent();
            dgCayKho.ItemsSource = _dsCayHienThi;
            CuonTrangMuot.Gan(this);
            DieuHuongBanPhim.Gan(this, chuyenBangEnter: false, boQuaDataGrid: false);
            Unloaded += (_, _) =>
            {
                try { _cts?.Cancel(); } catch { }
                _cts?.Dispose();
                _cts = null;
                try { _cayCts?.Cancel(); } catch { }
                _cayCts?.Dispose();
                _cayCts = null;
            };
        }

        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_daKhoiTao) return;
            _daKhoiTao = true;
            await KhoiTaoDuLieuAsync();
        }

        private async Task KhoiTaoDuLieuAsync()
        {
            BatDauTai();
            try
            {
                var tDonVi = _service.LayDonViAsync();
                var tLinhVuc = _service.LayLinhVucAsync();
                await Task.WhenAll(tDonVi, tLinhVuc);

                _dsDonVi = new List<DonViItem> { new DonViItem { Id = string.Empty, Ten = "-- Tất cả đơn vị --" } };
                _dsDonVi.AddRange(await tDonVi);
                cboDonVi.ItemsSource = _dsDonVi;
                cboDonVi.SelectedIndex = 0;

                _dsLinhVuc = new List<DanhMucItem> { new DanhMucItem { Id = 0, Ten = "-- Tất cả lĩnh vực --" } };
                _dsLinhVuc.AddRange(await tLinhVuc);
                cboLinhVuc.ItemsSource = _dsLinhVuc;
                cboLinhVuc.SelectedIndex = 0;

                cboTrangThai.SelectedIndex = 0;

                await NapKhoAsync();
            }
            catch (Exception ex)
            {
                ThongBao.BaoLoi("Không khởi tạo được sơ đồ kho", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private (string? idDonVi, int? idLinhVuc, string? trangThai) LayBoLoc()
        {
            string? idDonVi = (cboDonVi.SelectedItem as DonViItem)?.Id;
            if (string.IsNullOrWhiteSpace(idDonVi)) idDonVi = null;

            int? idLinhVuc = (cboLinhVuc.SelectedItem as DanhMucItem)?.Id;
            if (idLinhVuc == 0) idLinhVuc = null;

            string? trangThai = null;
            if (cboTrangThai.SelectedIndex > 0 && cboTrangThai.SelectedItem is ComboBoxItem cbi)
                trangThai = cbi.Content?.ToString();

            return (idDonVi, idLinhVuc, trangThai);
        }

        private string TaoKhoaBoLoc(string? idDonVi, int? idLinhVuc, string? trangThai)
            => $"{idDonVi ?? ""}|{idLinhVuc?.ToString() ?? ""}|{trangThai ?? ""}";

        private void XoaCache()
        {
            _cacheKhoKey = null;
            _cacheCayKey = null;
            _cacheBangKey = null;
        }

        private async void BtnLoc_Click(object sender, RoutedEventArgs e)
        {
            XoaCache();
            await TaiLaiTheoTabHienTaiAsync();
        }

        private async void BtnXoaBoLoc_Click(object sender, RoutedEventArgs e)
        {
            cboDonVi.SelectedIndex = 0;
            cboLinhVuc.SelectedIndex = 0;
            cboTrangThai.SelectedIndex = 0;
            XoaCache();
            await TaiLaiTheoTabHienTaiAsync();
        }

        #endregion

        #region Điều hướng Tab & Tải dữ liệu phân cấp

        private async void TcChinh_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_daKhoiTao || !ReferenceEquals(e.Source, tcChinh)) return;

            if (tcChinh.SelectedIndex == 0) await NapKhoAsync();
            else if (tcChinh.SelectedIndex == 1) await NapCayAsync();
            else if (tcChinh.SelectedIndex == 2) await NapBangAsync();
        }

        private async void TcSoDo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_daKhoiTao || !ReferenceEquals(e.Source, tcSoDo)) return;

            int tab = tcSoDo.SelectedIndex;
            if (tab == 0) await NapKhoAsync();
            else if (tab == 1 && _khoChon != null) await NapKeAsync(_khoChon);
            else if (tab == 2 && _keChon != null) await NapNganAsync(_keChon);
            else if (tab == 3 && _nganChon != null) await NapHopAsync(_nganChon);
            else if (tab == 4 && _hopChon != null) await NapHoSoAsync(_hopChon);
        }

        private async Task TaiLaiTheoTabHienTaiAsync()
        {
            if (tcChinh.SelectedIndex == 0)
            {
                await NapKhoAsync();
                tcSoDo.SelectedIndex = 0;
            }
            else if (tcChinh.SelectedIndex == 1)
            {
                await NapCayAsync();
            }
            else if (tcChinh.SelectedIndex == 2)
            {
                await NapBangAsync();
            }
        }

        private CancellationToken TaoTokenMoi()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();
            return _cts.Token;
        }

        private async Task NapKhoAsync()
        {
            var (idDonVi, idLinhVuc, trangThai) = LayBoLoc();
            string key = TaoKhoaBoLoc(idDonVi, idLinhVuc, trangThai);
            if (key == _cacheKhoKey && icKho.ItemsSource != null) return;

            CancellationToken ct = TaoTokenMoi();
            BatDauTai();
            try
            {
                var ds = await _service.LayDanhSachKhoAsync(idDonVi, idLinhVuc, trangThai, ct);
                if (ct.IsCancellationRequested) return;

                _dsKho = ds;
                _cacheKhoKey = key;
                CapNhatGiaoDienKho();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được danh sách kho", ex, Window.GetWindow(this));  
            }
            finally
            {
                KetThucTai();
            }
        }

        private async Task NapKeAsync(KhoSoDoItem kho)
        {
            CancellationToken ct = TaoTokenMoi();
            _khoChon = kho;
            BatDauTai();
            try
            {
                var (_, idLinhVuc, trangThai) = LayBoLoc();
                var ds = await _service.LayDanhSachKeAsync(kho.IdKho, idLinhVuc, trangThai, ct);
                if (ct.IsCancellationRequested) return;

                _dsKe = ds;
                CapNhatGiaoDienKe(kho);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được danh sách kệ", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private async Task NapNganAsync(KeSoDoItem ke)
        {
            CancellationToken ct = TaoTokenMoi();
            _keChon = ke;
            BatDauTai();
            try
            {
                var (_, idLinhVuc, trangThai) = LayBoLoc();
                var ds = await _service.LayDanhSachNganAsync(ke.IdKe, idLinhVuc, trangThai, ct);
                if (ct.IsCancellationRequested) return;

                _dsNgan = ds;
                CapNhatGiaoDienNgan(ke);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được danh sách ngăn", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private async Task NapHopAsync(NganSoDoItem ngan)
        {
            CancellationToken ct = TaoTokenMoi();
            _nganChon = ngan;
            BatDauTai();
            try
            {
                var (_, idLinhVuc, _) = LayBoLoc();
                var ds = await _service.LayDanhSachHopAsync(ngan.IdNgan, idLinhVuc, ct);
                if (ct.IsCancellationRequested) return;

                _dsHop = ds;
                CapNhatGiaoDienHop(ngan);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được danh sách hộp", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private async Task NapHoSoAsync(HopSoDoItem hop)
        {
            CancellationToken ct = TaoTokenMoi();
            _hopChon = hop;
            BatDauTai();
            try
            {
                var ds = await _service.LayDanhSachHoSoTrongHopAsync(hop.IdHop, ct);
                if (ct.IsCancellationRequested) return;

                _dsHoSo = ds;
                CapNhatGiaoDienHoSo(hop);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được danh sách hồ sơ trong hộp", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        #endregion

        #region Cập nhật giao diện Sơ đồ (Kho -> Kệ -> Ngăn -> Hộp -> Hồ sơ)

        private void CapNhatGiaoDienKho()
        {
            string tenDonVi = (cboDonVi.SelectedItem as DonViItem)?.Ten ?? "Tất cả đơn vị";
            if (cboDonVi.SelectedIndex <= 0) tenDonVi = "tất cả đơn vị";
            tbKhoTitle.Text = "Kho thuộc " + tenDonVi;

            int tongHop = _dsKho.Sum(x => x.SoHop);
            tbKhoSub.Text = $"{_dsKho.Count} kho · {tongHop:N0} hộp lưu trữ";
            icKho.ItemsSource = NhomKhoTheoChiNhanh();
        }

        private List<KhoNhomItem> NhomKhoTheoChiNhanh()
        {
            var nhom = new List<KhoNhomItem>();
            var tim = new Dictionary<string, KhoNhomItem>();

            foreach (var kho in _dsKho)
            {
                string idDonVi = (kho.IdDonVi ?? string.Empty).Trim();
                string tenDonVi = string.IsNullOrWhiteSpace(kho.TenDonVi) ? "Chưa phân chi nhánh" : kho.TenDonVi;
                string khoa = idDonVi.Length > 0 ? idDonVi : tenDonVi;

                if (!tim.TryGetValue(khoa, out var g))
                {
                    g = new KhoNhomItem { IdDonVi = idDonVi, TenDonVi = tenDonVi };
                    tim[khoa] = g;
                    nhom.Add(g);
                }

                g.Children.Add(kho);
            }

            for (int i = 0; i < nhom.Count; i++)
            {
                var g = nhom[i];
                g.SoKho = g.Children.Count;
                g.SoKe = g.Children.Sum(x => x.SoKe);
                g.SoNgan = g.Children.Sum(x => x.SoNgan);
                g.SoHop = g.Children.Sum(x => x.SoHop);
                g.PhanTramSuDung = SoDoKhoService.TinhPhanTram(g.SoHop, g.SoNgan);
                g.TrangThai = SoDoKhoService.TinhTrangThaiTheoPhanTram(g.PhanTramSuDung, g.SoHop);
                g.IsExpanded = i == 0;
            }

            return nhom;
        }

        private void CapNhatGiaoDienKe(KhoSoDoItem kho)
        {
            tbKeTitle.Text = kho.TenKho;

            int tongHop = _dsKe.Sum(x => x.SoHop);
            int tongNgan = _dsKe.Sum(x => x.SoNgan);
            int pct = SoDoKhoService.TinhPhanTram(tongHop, tongNgan);
            tbKeSub.Text = $"{_dsKe.Count} kệ · {tongHop:N0} hộp lưu trữ";
            tbKeSucChua.Text = $"Sức chứa: {pct}%";
            pbKeSucChua.Value = pct;
            icKe.ItemsSource = _dsKe;
        }

        private void CapNhatGiaoDienNgan(KeSoDoItem ke)
        {
            tbNganTitle.Text = ke.TenKe;

            int tongHop = _dsNgan.Sum(x => x.SoHop);
            int tongSucChua = _dsNgan.Sum(x => x.SucChuaToiDa);
            int pct = SoDoKhoService.TinhPhanTram(tongHop, _dsNgan.Count);
            tbNganSub.Text = $"{_khoChon?.TenKho ?? "Kho"} · {_dsNgan.Count} ngăn · {tongHop} / {tongSucChua} hộp";
            tbNganSucChua.Text = $"Sức chứa: {pct}%";
            pbNganSucChua.Value = pct;
            icNgan.ItemsSource = _dsNgan;
        }

        private void CapNhatGiaoDienHop(NganSoDoItem ngan)
        {
            tbHopTitle.Text = $"{ngan.TenNgan} · {_keChon?.TenKe ?? ""}";
            tbHopSub.Text = $"{_khoChon?.TenKho ?? "Kho"} — các hộp lưu trữ vật lý";
            tbHopCount.Text = $"{_dsHop.Count} / {ngan.SucChuaToiDa} hộp";

            int idx = _dsNgan.FindIndex(x => x.IdNgan == ngan.IdNgan);
            btnNganTruoc.IsEnabled = idx > 0;
            btnNganSau.IsEnabled = idx >= 0 && idx < _dsNgan.Count - 1;
            icHop.ItemsSource = _dsHop;
        }

        private void CapNhatGiaoDienHoSo(HopSoDoItem hop)
        {
            tbHoSoTitle.Text = $"Hồ sơ trong {hop.TenHop}";
            tbHoSoSub.Text = $"{_khoChon?.TenKho ?? "Kho"} › {_keChon?.TenKe ?? "Kệ"} › {_nganChon?.TenNgan ?? "Ngăn"} › {hop.TenHop}";
            tbHoSoCount.Text = $"{_dsHoSo.Count} hồ sơ";
            icHoSo.ItemsSource = _dsHoSo;
        }

        private async void BtnKhoCard_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not KhoSoDoItem chon) return;
            await NapKeAsync(chon);
            tcSoDo.SelectedIndex = 1;
        }

        private async void BtnKeCard_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not KeSoDoItem chon) return;
            await NapNganAsync(chon);
            tcSoDo.SelectedIndex = 2;
        }

        private async void BtnNganCard_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not NganSoDoItem chon) return;
            await NapHopAsync(chon);
            tcSoDo.SelectedIndex = 3;
        }

        private async void BtnHopCard_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is not HopSoDoItem chon) return;
            await NapHoSoAsync(chon);
            tcSoDo.SelectedIndex = 4;
        }

        private async void BtnChuyenHopCard_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (((Button)sender).Tag is not HopSoDoItem chon) return;
            await MoChuyenHopAsync(new[] { TaoBangHopTuHop(chon) }, taiLaiBang: false);
        }

        private void BtnHoSoCard_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is HoSoTrongHopItem chon)
                MoChiTietHoSo(chon.IdHoSo);
        }

        #endregion

        #region Tab Cây & Tab Bảng

        private CancellationToken TaoTokenCayMoi()
        {
            _cayPhienBan++;
            try { _cayCts?.Cancel(); } catch { }
            _cayCts?.Dispose();
            _cayCts = new CancellationTokenSource();
            return _cayCts.Token;
        }

        private async Task NapCayAsync()
        {
            var (idDonVi, idLinhVuc, trangThai) = LayBoLoc();
            string key = TaoKhoaBoLoc(idDonVi, idLinhVuc, trangThai);
            if (key == _cacheCayKey && _dsCayHienThi.Count > 0) return;

            CancellationToken ct = TaoTokenCayMoi();
            int phienBan = _cayPhienBan;
            _cayIdLinhVuc = idLinhVuc;
            _cayTrangThai = trangThai;

            BatDauTai();
            try
            {
                var dsKho = await _service.LayDanhSachKhoAsync(idDonVi, idLinhVuc, trangThai, ct);
                if (ct.IsCancellationRequested || phienBan != _cayPhienBan) return;

                var nhom = new List<KhoNhomItem>();
                var tim = new Dictionary<string, KhoNhomItem>();
                foreach (var kho in dsKho)
                {
                    string dvId = (kho.IdDonVi ?? string.Empty).Trim();
                    string dvTen = string.IsNullOrWhiteSpace(kho.TenDonVi) ? "Chưa phân chi nhánh" : kho.TenDonVi;
                    string khoa = dvId.Length > 0 ? dvId : dvTen;
                    if (!tim.TryGetValue(khoa, out var g))
                    {
                        g = new KhoNhomItem { IdDonVi = dvId, TenDonVi = dvTen };
                        tim[khoa] = g;
                        nhom.Add(g);
                    }
                    g.Children.Add(kho);
                }

                var gocMoi = new List<CayNodeItem>(nhom.Count);
                foreach (var g in nhom)
                {
                    int soKho = g.Children.Count;
                    int soKe = g.Children.Sum(x => x.SoKe);
                    int soNgan = g.Children.Sum(x => x.SoNgan);
                    int soHop = g.Children.Sum(x => x.SoHop);
                    int pct = SoDoKhoService.TinhPhanTram(soHop, soNgan);
                    string tt = SoDoKhoService.TinhTrangThaiTheoPhanTram(pct, soHop);

                    var nodeCn = new CayNodeItem
                    {
                        Loai = LoaiNodeCay.ChiNhanh,
                        CapDo = 0,
                        IdDonVi = g.IdDonVi,
                        NhanCap = "CHI NHÁNH",
                        TieuDe = g.TenDonVi,
                        PhuDe = g.IdDonVi,
                        SoLuongText = $"{soKho} kho · {soKe} kệ · {soHop} hộp",
                        SucChuaText = $"{pct}%",
                        TrangThai = tt,
                        CoCon = soKho > 0,
                        DaTaiCon = true
                    };

                    foreach (var k in g.Children)
                    {
                        nodeCn.Children.Add(new CayNodeItem
                        {
                            Loai = LoaiNodeCay.Kho,
                            CapDo = 1,
                            Id = k.IdKho,
                            IdDonVi = k.IdDonVi,
                            NhanCap = "KHO",
                            TieuDe = k.TenKho,
                            PhuDe = k.GhiChu,
                            SoLuongText = $"{k.SoKe} kệ · {k.SoHop} hộp",
                            SucChuaText = $"{k.PhanTramSuDung}%",
                            TrangThai = k.TrangThai,
                            CoCon = k.SoKe > 0,
                            DaTaiCon = k.SoKe <= 0
                        });
                    }

                    gocMoi.Add(nodeCn);
                }

                _cayGoc = gocMoi;
                _dsCayHienThi.Clear();
                foreach (var cn in _cayGoc)
                    _dsCayHienThi.Add(cn);

                _cacheCayKey = key;
                int tongHop = dsKho.Sum(x => x.SoHop);
                tbCayTrangThai.Text = $"{_cayGoc.Count} chi nhánh · {dsKho.Count} kho · {tongHop:N0} hộp — bấm ▸ hoặc nhấp đúp để mở từng cấp";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được cây sơ đồ kho", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnMoDongNodeCay_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if (((Button)sender).Tag is CayNodeItem node)
                await ChuyenTrangThaiMoDongNodeAsync(node);
        }

        private async void DgCayKho_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgCayKho.SelectedItem is not CayNodeItem node) return;

            if (node.Loai == LoaiNodeCay.HoSo && node.IdHoSo.HasValue)
            {
                MoChiTietHoSo(node.IdHoSo.Value);
                return;
            }

            if (node.CoCon)
                await ChuyenTrangThaiMoDongNodeAsync(node);
        }

        private async Task ChuyenTrangThaiMoDongNodeAsync(CayNodeItem node)
        {
            if (!node.CoCon || node.DangTaiCon || node.Loai == LoaiNodeCay.Tam || node.Loai == LoaiNodeCay.HoSo)
                return;

            if (node.IsExpanded)
            {
                node.IsExpanded = false;
                XoaConDangHien(node);
                return;
            }

            node.IsExpanded = true;

            if (node.DaTaiCon)
            {
                ChenConVaoDanhSach(node);
                return;
            }

            CancellationToken ct = _cayCts?.Token ?? CancellationToken.None;
            int phienBan = _cayPhienBan;
            node.DangTaiCon = true;

            var nodeTam = CayNodeItem.TaoNodeTam(node.CapDo + 1);
            int viTriCha = _dsCayHienThi.IndexOf(node);
            if (viTriCha >= 0)
                _dsCayHienThi.Insert(viTriCha + 1, nodeTam);

            BatDauTai();
            try
            {
                var con = await TaiNodeConAsync(node, ct);
                if (ct.IsCancellationRequested || phienBan != _cayPhienBan) return;

                node.Children.Clear();
                if (con.Count == 0)
                    node.Children.Add(CayNodeItem.TaoNodeTam(node.CapDo + 1, "(Trống)"));
                else
                    node.Children.AddRange(con);

                node.DaTaiCon = true;
                _dsCayHienThi.Remove(nodeTam);

                if (node.IsExpanded && _dsCayHienThi.Contains(node))
                    ChenConVaoDanhSach(node);
            }
            catch (OperationCanceledException)
            {
                _dsCayHienThi.Remove(nodeTam);
                node.IsExpanded = false;
            }
            catch (Exception ex)
            {
                _dsCayHienThi.Remove(nodeTam);
                node.IsExpanded = false;
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được dữ liệu nhánh cây", ex, Window.GetWindow(this));
            }
            finally
            {
                node.DangTaiCon = false;
                KetThucTai();
            }
        }

        private void XoaConDangHien(CayNodeItem cha)
        {
            int idx = _dsCayHienThi.IndexOf(cha);
            if (idx < 0) return;

            int i = idx + 1;
            while (i < _dsCayHienThi.Count && _dsCayHienThi[i].CapDo > cha.CapDo)
                _dsCayHienThi.RemoveAt(i);
        }

        private void ChenConVaoDanhSach(CayNodeItem cha)
        {
            int idx = _dsCayHienThi.IndexOf(cha);
            if (idx < 0) return;

            int viTriChen = idx + 1;
            ChenDeQuy(cha.Children, ref viTriChen);
        }

        private void ChenDeQuy(List<CayNodeItem> dsCon, ref int viTriChen)
        {
            foreach (var con in dsCon)
            {
                _dsCayHienThi.Insert(viTriChen++, con);
                if (con.IsExpanded && con.Children.Count > 0)
                    ChenDeQuy(con.Children, ref viTriChen);
            }
        }

        private async Task<List<CayNodeItem>> TaiNodeConAsync(CayNodeItem node, CancellationToken ct)
        {
            var kq = new List<CayNodeItem>();
            if (node.Loai == LoaiNodeCay.Kho)
            {
                var dsKe = await _service.LayDanhSachKeAsync(node.Id, _cayIdLinhVuc, _cayTrangThai, ct);
                foreach (var ke in dsKe)
                {
                    kq.Add(new CayNodeItem
                    {
                        Loai = LoaiNodeCay.Ke,
                        CapDo = 2,
                        Id = ke.IdKe,
                        NhanCap = "KỆ",
                        TieuDe = ke.TenKe,
                        PhuDe = ke.GhiChu,
                        SoLuongText = $"{ke.SoNgan} ngăn · {ke.SoHop} hộp",
                        SucChuaText = $"{ke.PhanTramSuDung}%",
                        TrangThai = ke.TrangThai,
                        CoCon = ke.SoNgan > 0,
                        DaTaiCon = ke.SoNgan <= 0
                    });
                }
            }
            else if (node.Loai == LoaiNodeCay.Ke)
            {
                var dsNgan = await _service.LayDanhSachNganAsync(node.Id, _cayIdLinhVuc, _cayTrangThai, ct);
                foreach (var ngan in dsNgan)
                {
                    int pct = SoDoKhoService.TinhPhanTram(ngan.SoHop, 1);
                    kq.Add(new CayNodeItem
                    {
                        Loai = LoaiNodeCay.Ngan,
                        CapDo = 3,
                        Id = ngan.IdNgan,
                        NhanCap = "NGĂN",
                        TieuDe = ngan.TenNgan,
                        PhuDe = ngan.GhiChu,
                        SoLuongText = $"{ngan.SoHop}/{ngan.SucChuaToiDa} hộp",
                        SucChuaText = $"{pct}%",
                        TrangThai = ngan.TrangThai,
                        CoCon = ngan.SoHop > 0,
                        DaTaiCon = ngan.SoHop <= 0
                    });
                }
            }
            else if (node.Loai == LoaiNodeCay.Ngan)
            {
                var dsHop = await _service.LayDanhSachHopAsync(node.Id, _cayIdLinhVuc, ct); 
                foreach (var hop in dsHop)
                {
                    kq.Add(new CayNodeItem
                    {
                        Loai = LoaiNodeCay.Hop,
                        CapDo = 4,
                        Id = hop.IdHop,
                        NhanCap = "HỘP",
                        TieuDe = hop.TenHop,
                        PhuDe = string.IsNullOrWhiteSpace(hop.GhiChu) ? hop.TenLinhVuc : $"{hop.GhiChu} · {hop.TenLinhVuc}",
                        SoLuongText = $"{hop.SoHoSo} hồ sơ",
                        SucChuaText = "—",
                        TrangThai = hop.SoHoSo > 0 ? "Còn chỗ" : "Đang trống",
                        CoCon = hop.SoHoSo > 0,
                        DaTaiCon = hop.SoHoSo <= 0
                    });
                }
            }
            else if (node.Loai == LoaiNodeCay.Hop)
            {
                var dsHs = await _service.LayDanhSachHoSoTrongHopAsync(node.Id, ct);
                foreach (var hs in dsHs)
                {
                    kq.Add(new CayNodeItem
                    {
                        Loai = LoaiNodeCay.HoSo,
                        CapDo = 5,
                        Id = hs.IdHoSo,
                        IdHoSo = hs.IdHoSo,
                        NhanCap = "HỒ SƠ",
                        TieuDe = string.IsNullOrWhiteSpace(hs.MaHoSo) ? hs.TenHoSo : $"{hs.MaHoSo} · {hs.TenHoSo}",
                        PhuDe = string.IsNullOrWhiteSpace(hs.TenLinhVuc) ? hs.TenDonVi : $"{hs.TenLinhVuc} · {hs.TenDonVi}",
                        SoLuongText = $"{hs.SoLuongVB} văn bản",
                        SucChuaText = "—",
                        TrangThai = string.Empty,
                        CoCon = false,
                        DaTaiCon = true
                    });
                }
            }
            return kq;
        }

        private void BtnThuGonCay_Click(object sender, RoutedEventArgs e)
        {
            ThuGonDeQuy(_cayGoc);
            _dsCayHienThi.Clear();
            foreach (var cn in _cayGoc)
                _dsCayHienThi.Add(cn);
        }

        private static void ThuGonDeQuy(IEnumerable<CayNodeItem> ds)
        {
            foreach (var n in ds)
            {
                if (n.IsExpanded) n.IsExpanded = false;
                if (n.Children.Count > 0) ThuGonDeQuy(n.Children);
            }
        }

        private async void BtnTaiLaiCay_Click(object sender, RoutedEventArgs e)
        {
            _cacheCayKey = null;
            await NapCayAsync();
        }

        private async Task NapBangAsync()
        {
            var (idDonVi, idLinhVuc, _) = LayBoLoc();
            string key = TaoKhoaBoLoc(idDonVi, idLinhVuc, null);
            if (key == _cacheBangKey && dgHop.ItemsSource != null) return;

            CancellationToken ct = TaoTokenMoi();
            BatDauTai();
            try
            {
                var ds = await _service.LayBangHopAsync(idDonVi, idLinhVuc, ct);
                if (ct.IsCancellationRequested) return;

                _cacheBangKey = key;
                dgHop.ItemsSource = ds;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    ThongBao.BaoLoi("Không tải được bảng danh sách hộp", ex, Window.GetWindow(this));
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void DgHop_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dgHop.SelectedItem is not BangHopItem item) return;

            var hop = new HopSoDoItem
            {
                IdHop = item.IdHop,
                IdNgan = item.IdNgan,
                TenHop = item.MaHop,
                GhiChu = item.TenHop,
                TenLinhVuc = item.LinhVuc,
                SoHoSo = item.SoTaiLieu
            };
            tcChinh.SelectedIndex = 0;
            await NapHoSoAsync(hop);
            tcSoDo.SelectedIndex = 4;
        }

        #endregion

        #region Chuyển ngăn, Chuyển hộp & Thêm mới

        private async void BtnNganTruoc_Click(object sender, RoutedEventArgs e)
        {
            if (_nganChon == null) return;
            int idx = _dsNgan.FindIndex(x => x.IdNgan == _nganChon.IdNgan);
            if (idx > 0) await NapHopAsync(_dsNgan[idx - 1]);
        }

        private async void BtnNganSau_Click(object sender, RoutedEventArgs e)
        {
            if (_nganChon == null) return;
            int idx = _dsNgan.FindIndex(x => x.IdNgan == _nganChon.IdNgan);
            if (idx >= 0 && idx < _dsNgan.Count - 1) await NapHopAsync(_dsNgan[idx + 1]);  
        }

        private async void BtnChuyenHopHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_hopChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một hộp trước khi chuyển.", "Thông báo", Window.GetWindow(this));
                return;
            }

            await MoChuyenHopAsync(new[] { TaoBangHopTuHop(_hopChon) }, taiLaiBang: false);
        }

        private async void BtnChuyenHopBang_Click(object sender, RoutedEventArgs e)
        {
            if (dgHop.ItemsSource is not IEnumerable<BangHopItem> ds)
            {
                ThongBao.CanhBao("Chưa có dữ liệu hộp để chuyển.", "Thông báo", Window.GetWindow(this));
                return;
            }

            List<BangHopItem> dsChon = ds.Where(x => x.IsSelected).ToList();
            if (dsChon.Count == 0 && dgHop.SelectedItem is BangHopItem dongHienTai)
                dsChon.Add(dongHienTai);

            if (dsChon.Count == 0)
            {
                ThongBao.CanhBao("Vui lòng tích chọn ít nhất một hộp để chuyển.", "Thông báo", Window.GetWindow(this));
                return;
            }

            await MoChuyenHopAsync(dsChon, taiLaiBang: true);
        }

        private BangHopItem TaoBangHopTuHop(HopSoDoItem hop)
        {
            string viTri = string.Join(" › ", new[]
            {
                _khoChon?.TenKho,
                _keChon?.TenKe,
                _nganChon?.TenNgan
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

            return new BangHopItem
            {
                IdHop = hop.IdHop,
                IdNgan = hop.IdNgan,
                IdKe = _keChon?.IdKe ?? 0,
                IdKho = _khoChon?.IdKho ?? 0,
                MaHop = hop.TenHop,
                TenHop = hop.GhiChu,
                LinhVuc = hop.TenLinhVuc,
                ViTri = viTri,
                SoTaiLieu = hop.SoHoSo
            };
        }

        private async Task MoChuyenHopAsync(IEnumerable<BangHopItem> dsHopCanChuyen, bool taiLaiBang)
        {
            var ds = dsHopCanChuyen.ToList();
            if (ds.Count == 0) return;

            var dlg = new ChuyenHopWindow(_service, ds)
            {
                Owner = Window.GetWindow(this)
            };

            if (dlg.ShowDialog() != true) return;

            XoaCache();
            ThongBao.ThongTin(ds.Count == 1 ? "Đã chuyển hộp sang vị trí mới thành công." : $"Đã chuyển {ds.Count} hộp sang vị trí mới thành công.", "Thông báo", Window.GetWindow(this));  

            if (taiLaiBang)
            {
                await NapBangAsync();
                return;
            }

            if (_nganChon != null)
            {
                await NapHopAsync(_nganChon);
                if (tcSoDo.SelectedIndex == 4 && _hopChon != null && ds.Any(x => x.IdHop == _hopChon.IdHop))
                    tcSoDo.SelectedIndex = 3;
            }
            else
            {
                await TaiLaiTheoTabHienTaiAsync();
            }
        }

        private async void BtnThemKho_Click(object sender, RoutedEventArgs e)
        {
            string? idDonVi = (cboDonVi.SelectedItem as DonViItem)?.Id;
            if (string.IsNullOrWhiteSpace(idDonVi))
                idDonVi = _dsDonVi.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.Id))?.Id;

            if (string.IsNullOrWhiteSpace(idDonVi))
            {
                ThongBao.CanhBao("Chưa có dữ liệu đơn vị trong CSDL để tạo kho.", "Thông báo", Window.GetWindow(this));
                return;
            }

            if (!HoiNhapNhanh("Thêm kho mới", "Tên kho:", "Ghi chú (tùy chọn):", out string ten, out string ghiChu))  
                return;

            BatDauTai();
            try
            {
                await _service.ThemKhoAsync(ten, ghiChu, idDonVi);
                XoaCache();
                await NapKhoAsync();
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không thêm được kho mới", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnSuaKhoHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_khoChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kho để sửa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!HoiNhapNhanh($"Sửa kho \"{_khoChon.TenKho}\"", "Tên kho:", "Ghi chú (tùy chọn):", out string ten, out string ghiChu, _khoChon.TenKho, _khoChon.GhiChu, 255, 500))
                return;

            BatDauTai();
            try
            {
                await _service.SuaKhoAsync(_khoChon.IdKho, ten, ghiChu);
                _khoChon.TenKho = ten;
                _khoChon.GhiChu = ghiChu;
                XoaCache();
                await NapKeAsync(_khoChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không cập nhật được kho", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnXoaKhoHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_khoChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kho để xóa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!ThongBao.XacNhan($"Bạn có chắc chắn muốn xóa kho \"{_khoChon.TenKho}\"?\n(Hệ thống sẽ chặn xóa nếu kho còn kệ hoặc hồ sơ đang lưu.)", "Xác nhận xóa kho", MessageBoxImage.Warning, Window.GetWindow(this)))
                return;

            BatDauTai();
            try
            {
                await _service.XoaKhoAsync(_khoChon.IdKho, _khoChon.TenKho);
                _khoChon = null;
                _keChon = null;
                _nganChon = null;
                _hopChon = null;
                XoaCache();
                await NapKhoAsync();
                tcSoDo.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không xóa được kho", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnThemKe_Click(object sender, RoutedEventArgs e)
        {
            if (_khoChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kho trước khi thêm kệ.", "Thông báo", Window.GetWindow(this)); 
                return;
            }

            if (!HoiNhapNhanh($"Thêm kệ vào {_khoChon.TenKho}", "Tên kệ:", "Ghi chú (tùy chọn):", out string ten, out string ghiChu))  

            BatDauTai();
            try
            {
                await _service.ThemKeAsync(ten, ghiChu, _khoChon.IdKho);
                XoaCache();
                await NapKeAsync(_khoChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không thêm được kệ mới", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnSuaKeHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_keChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kệ để sửa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!HoiNhapNhanh($"Sửa kệ \"{_keChon.TenKe}\"", "Tên kệ:", "Ghi chú (tuỳ chọn):", out string ten, out string ghiChu, _keChon.TenKe, _keChon.GhiChu, 255, 500))
                return;

            BatDauTai();
            try
            {
                await _service.SuaKeAsync(_keChon.IdKe, ten, ghiChu);
                _keChon.TenKe = ten;
                _keChon.GhiChu = ghiChu;
                XoaCache();
                await NapNganAsync(_keChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không cập nhật được kệ", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnXoaKeHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_keChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kệ để xóa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!ThongBao.XacNhan($"Bạn có chắc chắn muốn xóa kệ \"{_keChon.TenKe}\"?\n(Hệ thống sẽ chặn xóa nếu kệ còn ngăn, hộp hoặc hồ sơ đang lưu.)", "Xác nhận xóa kệ", MessageBoxImage.Warning, Window.GetWindow(this)))
                return;

            BatDauTai();
            try
            {
                await _service.XoaKeAsync(_keChon.IdKe, _keChon.TenKe);
                _keChon = null;
                _nganChon = null;
                _hopChon = null;
                XoaCache();
                if (_khoChon != null)
                {
                    await NapKeAsync(_khoChon);
                    tcSoDo.SelectedIndex = 1;
                }
                else
                {
                    await NapKhoAsync();
                    tcSoDo.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không xóa được kệ", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnThemNgan_Click(object sender, RoutedEventArgs e)
        {
            if (_keChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một kệ trước khi thêm ngăn.", "Thông báo", Window.GetWindow(this));
                return;
            }

            if (!HoiNhapNhanh($"Thêm ngăn vào {_keChon.TenKe}", "Tên ngăn:", "Ghi chú (tùy chọn):", out string ten, out string ghiChu))
                return;

            BatDauTai();
            try
            {
                await _service.ThemNganAsync(ten, ghiChu, _keChon.IdKe);
                XoaCache();
                await NapNganAsync(_keChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không thêm được ngăn mới", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnSuaNganHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_nganChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một ngăn để sửa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!HoiNhapNhanh($"Sửa ngăn \"{_nganChon.TenNgan}\"", "Tên ngăn:", "Ghi chú (tùy chọn):", out string ten, out string ghiChu, _nganChon.TenNgan, _nganChon.GhiChu, 255, 500))
                return;

            BatDauTai();
            try
            {
                await _service.SuaNganAsync(_nganChon.IdNgan, ten, ghiChu);
                _nganChon.TenNgan = ten;
                _nganChon.GhiChu = ghiChu;
                XoaCache();
                await NapHopAsync(_nganChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không cập nhật được ngăn", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnXoaNganHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_nganChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một ngăn để xóa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!ThongBao.XacNhan($"Bạn có chắc chắn muốn xóa ngăn \"{_nganChon.TenNgan}\"?\n(Hệ thống sẽ chặn xóa nếu ngăn còn hộp hoặc hồ sơ bản đồ đang lưu.)", "Xác nhận xoa ngăn", MessageBoxImage.Warning, Window.GetWindow(this)))
                return;

            BatDauTai();
            try
            {
                await _service.XoaNganAsync(_nganChon.IdNgan, _nganChon.TenNgan);
                _nganChon = null;
                _hopChon = null;
                XoaCache();
                if (_keChon != null)
                {
                    await NapNganAsync(_keChon);
                    tcSoDo.SelectedIndex = 2;
                }
                else
                {
                    await NapKhoAsync();
                    tcSoDo.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không xóa được ngăn", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnThemHop_Click(object sender, RoutedEventArgs e)
        {
            if (_nganChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một ngăn trước khi thêm hộp.", "Thông báo", Window.GetWindow(this));
                return;
            }

            if (!HoiNhapNhanh($"Thêm hộp vào {_nganChon.TenNgan}", "Mã hộp (tối đa 20 ký tự):", "Tên / ghi chú hộp (tối đa 50 ký tự):", out string ten, out string ghiChu, "", "", 20, 50))
                return;

            if (ten.Length > 20)
            {
                ThongBao.CanhBao("Mã hộp không được vượt quá 20 ký tự.", "Thông báo", Window.GetWindow(this));
                return;
            }

            int? idLinhVuc = (cboLinhVuc.SelectedItem as DanhMucItem)?.Id;
            if (idLinhVuc == 0) idLinhVuc = null;

            BatDauTai();
            try
            {
                await _service.ThemHopAsync(ten, ghiChu, _nganChon.IdNgan, _khoChon?.IdDonVi, idLinhVuc);
                XoaCache();
                await NapHopAsync(_nganChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không thêm được hộp mới", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnSuaHopHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_hopChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một hộp để sửa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!HoiNhapNhanh($"Sửa hộp \"{_hopChon.TenHop}\"", "Mã hộp (tối đa 20 ký tự):", "Tên / ghi chú hộp :", out string ten, out string ghiChu, _hopChon.TenHop, _hopChon.GhiChu, 20, 50))
                return;

            if (ten.Length > 20)
            {
                ThongBao.CanhBao("Mã hộp không được vượt quá 20 ký tự.", "Thông báo", Window.GetWindow(this));
                return;
            }

            BatDauTai();
            try
            {
                await _service.SuaHopAsync(_hopChon.IdHop, ten, ghiChu);
                _hopChon.TenHop = ten;
                _hopChon.GhiChu = ghiChu;
                XoaCache();
                await NapHoSoAsync(_hopChon);
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không cập nhật được hộp", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private async void BtnXoaHopHienTai_Click(object sender, RoutedEventArgs e)
        {
            if (_hopChon == null)
            {
                ThongBao.CanhBao("Vui lòng chọn một hộp để xóa.", "Thông báo", Window.GetWindow(this));
                return;
            }
            if (!ThongBao.XacNhan($"Bạn có chắc chắn muốn xóa hộp \"{_hopChon.TenHop}\"?\n(Hệ thống sẽ chặn xóa nếu hộp còn hồ sơ đang lưu.)", "Xác nhận xoá hộp", MessageBoxImage.Warning, Window.GetWindow(this)))
                return;

            BatDauTai();
            try
            {
                await _service.XoaHopAsync(_hopChon.IdHop, _hopChon.TenHop);
                _hopChon = null;
                XoaCache();
                if (_nganChon != null)
                {
                    await NapHopAsync(_nganChon);
                    tcSoDo.SelectedIndex = 3;
                }
                else
                {
                    await NapKhoAsync();
                    tcSoDo.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                BaoLoiThaoTacKho("Không xóa được hộp", ex);
            }
            finally
            {
                KetThucTai();
            }
        }

        private void BaoLoiThaoTacKho(string tieuDe, Exception ex)
        {
            if (ex is SqlException sqlEx && sqlEx.Number >= 50000)
            {
                ThongBao.CanhBao(sqlEx.Message, "Thông báo", Window.GetWindow(this));  
                return;
            }
            ThongBao.BaoLoi(tieuDe, ex, Window.GetWindow(this));
        }

        private async void BtnThemHoSo_Click(object sender, RoutedEventArgs e)
        {
            var win = new Window
            {
                Title = "Nhập hồ sơ đất đai",
                Content = new NhapHoSoDatDai(),
                Width = 1120,
                Height = 760,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();

            XoaCache();
            if (_hopChon != null) await NapHoSoAsync(_hopChon);
        }

        #endregion

        #region Tiện ích giao diện

        private void MoChiTietHoSo(int idHoSo)
        {
            var win = new Window
            {
                Title = "Chi tiết hồ sơ",
                Content = new ChiTietHoSo(idHoSo),
                Width = 1120,
                Height = 760,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this)
            };
            win.ShowDialog();
        }

        private void BatDauTai()
        {
            _dangTaiDem++;
            bdDangTai.Visibility = Visibility.Visible;
        }

        private void KetThucTai()
        {
            if (_dangTaiDem > 0) _dangTaiDem--;
            if (_dangTaiDem == 0)
                bdDangTai.Visibility = Visibility.Collapsed;
        }

        private bool HoiNhapNhanh(string tieuDe, string nhan1, string nhan2, out string giaTri1, out string giaTri2,
            string macDinh1 = "", string macDinh2 = "", int maxLength1 = 255, int maxLength2 = 500)
        {
            giaTri1 = string.Empty;
            giaTri2 = string.Empty;

            var txt1 = new TextBox { Height = 32, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 4, 0, 10), Text = macDinh1 ?? string.Empty, MaxLength = maxLength1 };
            var txt2 = new TextBox { Height = 32, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 4, 0, 14), Text = macDinh2 ?? string.Empty, MaxLength = maxLength2 };
            var btnOk = new Button { Content = "Lưu", Width = 80, Height = 32, IsDefault = true, Style = (Style)FindResource("CustomFlatButtonPrimary") };
            var btnCancel = new Button { Content = "Hủy", Width = 80, Height = 32, IsCancel = true, Margin = new Thickness(0, 0, 8, 0), Style = (Style)FindResource("CustomFlatButtonMenu") };

            var pnlBtn = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            pnlBtn.Children.Add(btnCancel);
            pnlBtn.Children.Add(btnOk);

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock { Text = nhan1, FontWeight = FontWeights.SemiBold });
            root.Children.Add(txt1);
            root.Children.Add(new TextBlock { Text = nhan2, FontWeight = FontWeights.SemiBold });
            root.Children.Add(txt2);
            root.Children.Add(pnlBtn);

            var dlg = new Window
            {
                Title = tieuDe,
                Content = root,
                Width = 380,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Window.GetWindow(this)
            };

            btnOk.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txt1.Text))
                {
                    ThongBao.CanhBao("Vui lòng nhập thông tin bắt buộc.", "Thông báo", dlg);
                    txt1.Focus();
                    return;
                }
                dlg.DialogResult = true;
            };

            DieuHuongBanPhim.Gan(dlg, chuyenBangEnter: false, oDauTien: txt1, nutLuu: btnOk, boQuaDataGrid: false);
            txt1.Focus();
            if (dlg.ShowDialog() != true) return false;

            giaTri1 = txt1.Text.Trim();
            giaTri2 = txt2.Text.Trim();
            return true;

        }

        #endregion
    }
}
