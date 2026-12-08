using System.Collections.Generic;
using System.Linq;

namespace FPS
{
    internal static class MissingFilesList
    {
        internal sealed class ChapterFiles
        {
            public CampaignChapter Chapter;
            public CampaignFileDefinition[] Found, Missing;
            public int Total, HiddenMissingCount;
        }

        public static IEnumerable<ChapterFiles> For(CampaignContentCatalog catalog, ulong discovered,
            CampaignChapter current, bool campaignCompleted = false)
        {
            if (catalog?.files == null) yield break;

            foreach (var group in catalog.files.Where(file => file != null && file.id != CampaignFileId.None && file.chapter <= current)
                         .OrderBy(file => file.chapter).ThenBy(file => file.order).GroupBy(file => file.chapter))
            {
                var found = new List<CampaignFileDefinition>();
                var missing = new List<CampaignFileDefinition>();
                foreach (var file in group)
                {
                    if ((discovered & CampaignState.FileBit(file.id)) != 0) found.Add(file);
                    else missing.Add(file);
                }

                bool showTitles = group.Key < current || campaignCompleted;
                yield return new ChapterFiles
                {
                    Chapter = group.Key,
                    Found = found.ToArray(),
                    Missing = showTitles ? missing.ToArray() : System.Array.Empty<CampaignFileDefinition>(),
                    Total = found.Count + missing.Count,
                    HiddenMissingCount = showTitles ? 0 : missing.Count
                };
            }
        }
    }
}
