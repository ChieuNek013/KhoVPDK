using System.Threading.Tasks;

namespace UI
{

    public interface IRecordTab
    {
        Task LoadAsync(int idHoSo);

        bool HasChanges { get; }
    }

}
