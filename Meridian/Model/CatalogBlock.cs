using Meridian.Interfaces;
using System.Collections.Generic;

namespace Meridian.Model
{
    public class CatalogBlock
    {
        public string Id { get; set; }

        public string Title { get; set; }

        public string Subtitle { get; set; }

        public string Source { get; set; }

        public List<IAudio> Tracks { get; set; }

        public List<IPlaylist> Playlists { get; set; }

        public CatalogBlock()
        {

        }
    }
}
