using Ironhorse.Game;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class ShareTests
    {
        [Test]
        public void InvitationNamesTheTown()
        {
            StringAssert.Contains("Dry Gulch", UIRoot.ShareLine("  Dry Gulch "));
            StringAssert.Contains("Ironhorse Frontier", UIRoot.ShareLine("Dry Gulch"));
        }

        [Test]
        public void InvitationWithoutATownStillReads()
        {
            foreach (var town in new[] { null, "", "   " })
            {
                string line = UIRoot.ShareLine(town);
                StringAssert.Contains("Ironhorse Frontier", line);
                StringAssert.DoesNotContain("out of  ", line);
                StringAssert.DoesNotContain(" in  ", line);
            }
        }

        [Test]
        public void EachPlatformSharesItsOwnStorePage()
        {
            StringAssert.StartsWith("https://play.google.com/store/apps/details?id=com.rushingtech.ironhorsefrontier", UIRoot.SharePage(true));
            StringAssert.StartsWith("https://apps.apple.com/app/id6830036020", UIRoot.SharePage(false));
            StringAssert.DoesNotContain("write-review", UIRoot.SharePage(false));
        }
    }
}
