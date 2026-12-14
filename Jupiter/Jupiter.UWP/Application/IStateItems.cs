using Windows.Foundation.Collections;

namespace Jupiter.Application
{
    public interface IStateItems : IPropertySet
    {
        bool TryGet<T>(string key, out T value);

        T Get<T>(string key);
    }
}
