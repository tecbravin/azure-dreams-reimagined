using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using AzureDreamsReimagined;

namespace AzureDreams.Reimagined.EditorTests
{
    public sealed class SeraphimHdTests
    {
        [TestCase(0, -1)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 3)]
        [TestCase(4, 4)]
        [TestCase(5, 5)]
        [TestCase(6, 0)]
        [TestCase(9, 0)]
        [TestCase(10, -1)]
        public void CinematicCelsSelectValidFrames(int cel, int expected)
        {
            var method = typeof(KohSpriteView).GetMethod("SeraphimHdFrameIndex",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That((int)method.Invoke(null, new object[] { cel }), Is.EqualTo(expected));
        }

        [Test]
        public void CinematicTextureHasExpectedDimensionsAndAlpha()
        {
            const string path = "Assets/AzureDreams/Resources/Reimagined/Tower/KohSeraphimStrikeHD.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.That(texture, Is.Not.Null);
            Assert.That(texture.width, Is.EqualTo(1536));
            Assert.That(texture.height, Is.EqualTo(1024));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.alphaSource, Is.EqualTo(TextureImporterAlphaSource.FromInput));
        }
    }
}