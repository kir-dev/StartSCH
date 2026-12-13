using StartSch.Services;

namespace StartSch.Tests;

[TestClass]
public sealed class FontCacheTests
{
    [TestMethod]
    public void MaterialIconNames_AreSortedAlphabeticallyAndUnique()
    {
        var icons = FontCache.MaterialIconNames;
        Assert.IsNotEmpty(icons);

        for (int i = 1; i < icons.Count; i++)
        {
            int cmp = string.CompareOrdinal(icons[i - 1], icons[i]);
            Assert.IsTrue(
                cmp < 0,
                $"MaterialIconNames must be strictly sorted in ascending ordinal order without duplicates, " +
                $"but '{icons[i - 1]}' precedes '{icons[i]}' at index {i}."
            );
        }
    }
}
