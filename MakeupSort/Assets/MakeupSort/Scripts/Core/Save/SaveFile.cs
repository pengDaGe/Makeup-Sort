using System.IO;
using System.Text;

namespace MakeupSort.Core
{
    /// <summary>本机存档文件。先写临时文件再替换，写到一半被杀掉也不会损坏原文件。</summary>
    public sealed class SaveFile
    {
        readonly string path;

        public SaveFile(string path)
        {
            this.path = path;
        }

        /// <summary>存档读不出时，原文件移到这里备查。</summary>
        public string BrokenPath => path + ".broken";

        public bool Exists => File.Exists(path);

        public string Read() => File.ReadAllText(path);

        public void Write(string text)
        {
            var temp = path + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        public void SetAsideAsBroken()
        {
            File.Delete(BrokenPath);
            File.Move(path, BrokenPath);
        }
    }
}
