using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace UI
{

    public class MucLucItem : INotifyPropertyChanged
    {
        private int _stt;
        private string _soKyHieu = "";
        private DateTime? _ngayThang;
        private string _loaiBan = "";
        private string _tacgiaVB = "";
        private string _toSo = "";
        private string _noiDung = "";
        private string _ghiChu = "";
        private string _loi = "";

        public int STT { get { return _stt; } set { SetField(ref _stt, value); } }
        public string SoKyHieu { get { return _soKyHieu; } set { SetField(ref _soKyHieu, value ?? ""); } }

        public DateTime? NgayThang
        {
            get { return _ngayThang; }
            set { if (SetField(ref _ngayThang, value) && value.HasValue) NgayRaw = null; }
        }

        public string TacGiaVB
        {
            get { return _tacgiaVB; }
            set { SetField(ref _tacgiaVB, value ?? ""); }
        }

        public string LoaiBan
        {
            get { return _loaiBan; }
            set { if (SetField(ref _loaiBan, value ?? "") && !string.IsNullOrWhiteSpace(value)) LoaiBanRaw = null; }
        }

        public string ToSo { get { return _toSo; } set { SetField(ref _toSo, value ?? ""); } }
        public string NoiDung { get { return _noiDung; } set { SetField(ref _noiDung, value ?? ""); } }
        public string GhiChu { get { return _ghiChu; } set { SetField(ref _ghiChu, value ?? ""); } }

        public string Loi { get { return _loi; } set { SetField(ref _loi, value ?? ""); } }

        public string NgayRaw { get; set; }
        public string LoaiBanRaw { get; set; }

        public ICommand DeleteCommand { get; set; }

        public string Validate()
        {
            var errs = new List<string>();
            if (string.IsNullOrWhiteSpace(SoKyHieu) && string.IsNullOrWhiteSpace(NoiDung))
                errs.Add("Thiếu Số-Ký hiệu và Nội dung");
            if (!NgayThang.HasValue && !string.IsNullOrWhiteSpace(NgayRaw))
                errs.Add("Ngày không hợp lệ: \"" + NgayRaw + "\"");
            if (string.IsNullOrWhiteSpace(LoaiBan) && !string.IsNullOrWhiteSpace(LoaiBanRaw))
                errs.Add("Loại bản không nhận diện: \"" + LoaiBanRaw + "\"");
            if (string.IsNullOrWhiteSpace(TacGiaVB))
                errs.Add("Thiếu Tác Giả VB");
            return string.Join("; ", errs);
        }

        public MucLucItem Clone()
        {
            return new MucLucItem
            {
                SoKyHieu = SoKyHieu,
                NgayThang = NgayThang,
                LoaiBan = LoaiBan,
                ToSo = ToSo,
                NoiDung = NoiDung,
                TacGiaVB = TacGiaVB,
                GhiChu = GhiChu
            };
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            var h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
            return true;
        }
    }

    public class SimpleCommand : ICommand
    {
        private readonly Action _execute;
        public SimpleCommand(Action execute) { _execute = execute; }

        public bool CanExecute(object parameter) { return true; }
        public void Execute(object parameter) { _execute(); }
        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }
    }

}