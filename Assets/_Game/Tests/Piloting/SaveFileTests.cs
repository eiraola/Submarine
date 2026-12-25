using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Submarine.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace Submarine.Piloting.Tests
{
    /// <summary>Siempre en una carpeta temporal propia: nunca toca una partida real.</summary>
    public sealed class SaveFileTests
    {
        string folder, path, temporaryPath, backupPath;
        SaveFile file;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "partida.json");
            temporaryPath = Path.Combine(folder, "partida.tmp");
            backupPath = Path.Combine(folder, "partida.bak");
            file = new SaveFile(path);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(folder, recursive: true);

        [Test]
        public void StartsWithNothing()
        {
            Assert.IsFalse(file.Exists);
            Assert.IsFalse(file.TryRead(out _));
        }

        [Test]
        public void WritingTwiceKeepsTheSecond()
        {
            Write(100);
            Write(200);
            Assert.AreEqual(200, ReadMoney());
            Assert.IsFalse(File.Exists(temporaryPath));
        }

        [TestCase("")]
        [TestCase("{\"Version\":1,\"Mon")]
        [TestCase("esto no es una partida")]
        public void UnreadableFileIsKept(string content)
        {
            File.WriteAllText(path, content);
            Assert.IsFalse(file.TryRead(out _));
            Assert.IsTrue(file.Exists);
            Assert.AreEqual(content, File.ReadAllText(path));
        }

        [Test]
        public void HalfWrittenTemporaryDoesNotMatter()
        {
            Write(100);
            File.WriteAllText(temporaryPath, "{\"Version\":1,\"Mon");
            Assert.AreEqual(100, ReadMoney());
            Write(200);
            Assert.AreEqual(200, ReadMoney());
        }

        [Test]
        public void TemporaryAloneIsNotASave()
        {
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(new SaveData { Money = 100 }));
            Assert.IsFalse(file.Exists);
            Assert.IsFalse(file.TryRead(out _));
        }

        [Test]
        public void BackupAloneIsRead()
        {
            Write(100);
            File.Move(path, backupPath);
            Assert.IsTrue(file.Exists);
            Assert.AreEqual(100, ReadMoney());
            Write(200);
            Assert.AreEqual(200, ReadMoney());
        }

        [Test]
        public void DeleteLeavesNothing()
        {
            Write(100);
            Write(200);
            File.WriteAllText(temporaryPath, "a medias");
            Assert.IsTrue(File.Exists(backupPath));
            file.Delete();
            Assert.IsEmpty(Directory.GetFiles(folder));
            Assert.IsFalse(file.Exists);
        }

        [Test]
        public void LockedFileKeepsThePreviousSave()
        {
            Write(100);
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                LogAssert.Expect(LogType.Exception, new Regex("Exception"));
                Assert.IsFalse(file.TryWrite(new SaveData { Money = 200 }));
                LogAssert.Expect(LogType.Exception, new Regex("Exception"));
                file.Delete();
            }

            Assert.AreEqual(100, ReadMoney());
        }

        void Write(int money) => Assert.IsTrue(file.TryWrite(new SaveData { Money = money }));

        int ReadMoney()
        {
            Assert.IsTrue(file.TryRead(out var data));
            return data.Money;
        }
    }
}
