using Ironhorse.Game;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    /// <summary>Deep links (UIRoot.Links.cs): the App Store in-app event opens ironhorse://christmas.</summary>
    public class DeepLinkTests
    {
        [Test]
        public void ParsesTheSchemeAndPath()
        {
            CollectionAssert.AreEqual(new[] { "christmas" }, UIRoot.ParseLink("ironhorse://christmas"));
            CollectionAssert.AreEqual(new[] { "christmas", "market" }, UIRoot.ParseLink("IRONHORSE://Christmas/Market/?from=event#x"));
            CollectionAssert.AreEqual(new[] { "shop" }, UIRoot.ParseLink(" ironhorse://shop "));
        }

        [Test]
        public void IgnoresOtherLinks()
        {
            Assert.IsNull(UIRoot.ParseLink(null));
            Assert.IsNull(UIRoot.ParseLink(""));
            Assert.IsNull(UIRoot.ParseLink("ironhorse://"));
            Assert.IsNull(UIRoot.ParseLink("https://apps.apple.com/app/id6830036020"));
            Assert.IsNull(UIRoot.ParseLink("otherapp://christmas"));
        }
    }
}
