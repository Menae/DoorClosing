using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GraduationProject.Tests
{
    public class TestShotsTests
    {
        [Test]
        public void PrepareUsesCurrentTestFolderAndClearsPreviousImages()
        {
            string expected = Path.Combine(Path.GetDirectoryName(Application.dataPath), "artifacts", "test-shots",
                nameof(TestShotsTests), nameof(PrepareUsesCurrentTestFolderAndClearsPreviousImages));
            Assert.That(TestShots.Folder, Is.EqualTo(expected));

            string first = TestShots.Prepare();
            try
            {
                Assert.That(first, Is.EqualTo(expected));
                string previousImage = Path.Combine(first, "previous.png");
                File.WriteAllBytes(previousImage, new byte[] { 1 });

                Assert.That(TestShots.Prepare(), Is.EqualTo(first));
                Assert.That(Directory.GetFileSystemEntries(first), Is.Empty);
            }
            finally
            {
                Directory.Delete(expected, recursive: true);
            }
        }
    }
}
