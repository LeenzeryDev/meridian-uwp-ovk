using Windows.Foundation.Collections;

namespace Jupiter.Collections
{
    internal class ObservableDictionaryChangedEventArgs<K> : IMapChangedEventArgs<K>
    {
        public ObservableDictionaryChangedEventArgs(CollectionChange change, K key)
        {
            CollectionChange = change;
            Key = key;
        }

        public CollectionChange CollectionChange { get; private set; }

        public K Key { get; private set; }
    }
}
