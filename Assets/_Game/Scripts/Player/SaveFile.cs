using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Un archivo de partida. Se escribe aparte y se cambia por el bueno al final: un corte deja entero el anterior.
    /// </summary>
    public sealed class SaveFile
    {
        readonly string path, temporaryPath, backupPath;

        public SaveFile(string path)
        {
            this.path = path;
            temporaryPath = Path.ChangeExtension(path, ".tmp");
            backupPath = Path.ChangeExtension(path, ".bak");
        }

        /// <summary>Hay algo guardado, se entienda o no.</summary>
        public bool Exists => File.Exists(path) || File.Exists(backupPath);

        /// <returns>Falso si no hay nada o no se entiende. No borra nada.</returns>
        public bool TryRead(out SaveData data)
        {
            data = null;
            if (!Exists)
            {
                return false;
            }

            try
            {
                // La copia solo se queda sola si algo cortó el cambio a mitad.
                var json = File.ReadAllText(File.Exists(path) ? path : backupPath);
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception exception) when (IsFileError(exception) || exception is ArgumentException)
            {
                Debug.LogWarning($"No se puede leer la partida guardada: {exception.Message}");
            }

            return data != null;
        }

        /// <returns>Falso si falla. Lo anterior sigue como estaba.</returns>
        public bool TryWrite(SaveData data)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));
                using (var stream = new FileStream(temporaryPath, FileMode.Create))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, backupPath);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }

                return true;
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                Debug.LogException(exception);
                return false;
            }
        }

        /// <summary>El bueno, el último: en otro orden, un corte recuperaría la copia de una partida perdida.</summary>
        public void Delete()
        {
            try
            {
                File.Delete(temporaryPath);
                File.Delete(backupPath);
                File.Delete(path);
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                Debug.LogException(exception);
            }
        }

        static bool IsFileError(Exception exception) => exception is IOException || exception is UnauthorizedAccessException;
    }
}
