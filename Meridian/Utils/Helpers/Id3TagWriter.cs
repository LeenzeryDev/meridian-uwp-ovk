using Meridian.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;

namespace Meridian.Utils.Helpers
{
    /// <summary>
    /// Zero-dependency ID3v2.3 tag and cover art writer compatible with UAP 10.0.14393.0, Windows 10 Mobile, and .NET Native.
    /// </summary>
    public static class Id3TagWriter
    {
        private static readonly Encoding Utf16LeWithBom = new UnicodeEncoding(bigEndian: false, byteOrderMark: true);

        public static async Task ApplyTagsAsync(
            StorageFile file,
            IAudio track,
            string albumTitle = null,
            uint trackNumber = 0,
            byte[] coverBytes = null,
            CancellationToken token = default(CancellationToken))
        {
            if (file == null || track == null)
                return;

            try
            {
                if (string.Equals(file.FileType, ".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    byte[] originalBytes;
                    using (var readStream = await file.OpenStreamForReadAsync())
                    using (var ms = new MemoryStream())
                    {
                        await readStream.CopyToAsync(ms, 81920, token);
                        originalBytes = ms.ToArray();
                    }

                    if (originalBytes != null && originalBytes.Length > 0)
                    {
                        var taggedBytes = WriteMp3Tags(
                            originalBytes,
                            track.Title,
                            track.Artist,
                            albumTitle,
                            trackNumber,
                            coverBytes);

                        if (taggedBytes != null && !ReferenceEquals(taggedBytes, originalBytes))
                        {
                            using (var writeStream = await file.OpenStreamForWriteAsync())
                            {
                                writeStream.SetLength(0);
                                await writeStream.WriteAsync(taggedBytes, 0, taggedBytes.Length, token);
                                await writeStream.FlushAsync(token);
                            }
                        }
                    }

                    return;
                }

                // Fallback for non-MP3 formats (.m4a, .flac, .wav, .wma) via WinRT MusicProperties
                var props = await file.Properties.GetMusicPropertiesAsync();
                bool changed = false;

                if (string.IsNullOrWhiteSpace(props.Title) && !string.IsNullOrWhiteSpace(track.Title))
                {
                    props.Title = track.Title;
                    changed = true;
                }

                if (string.IsNullOrWhiteSpace(props.Artist) && !string.IsNullOrWhiteSpace(track.Artist))
                {
                    props.Artist = track.Artist;
                    changed = true;
                }

                if (string.IsNullOrWhiteSpace(props.Album) && !string.IsNullOrWhiteSpace(albumTitle))
                {
                    props.Album = albumTitle;
                    changed = true;
                }

                if (props.TrackNumber == 0 && trackNumber > 0)
                {
                    props.TrackNumber = trackNumber;
                    changed = true;
                }

                if (changed)
                {
                    await props.SavePropertiesAsync();
                }
            }
            catch
            {
                // Tagging is best-effort and must never break a completed download
            }
        }

        public static byte[] WriteMp3Tags(
            byte[] originalMp3Bytes,
            string title,
            string artist,
            string album,
            uint trackNumber,
            byte[] coverBytes)
        {
            if (originalMp3Bytes == null || originalMp3Bytes.Length == 0)
                return originalMp3Bytes;

            var frames = new List<byte[]>();

            if (!string.IsNullOrWhiteSpace(title))
                frames.Add(BuildTextFrame("TIT2", title.Trim()));

            if (!string.IsNullOrWhiteSpace(artist))
                frames.Add(BuildTextFrame("TPE1", artist.Trim()));

            if (!string.IsNullOrWhiteSpace(album))
                frames.Add(BuildTextFrame("TALB", album.Trim()));

            if (trackNumber > 0)
                frames.Add(BuildTextFrame("TRCK", trackNumber.ToString()));

            if (coverBytes != null && coverBytes.Length >= 16)
                frames.Add(BuildApicFrame(coverBytes, DetectMimeType(coverBytes)));

            if (frames.Count == 0)
                return originalMp3Bytes;

            int audioOffset = GetAudioPayloadOffset(originalMp3Bytes);
            int audioLength = originalMp3Bytes.Length - audioOffset;
            if (audioLength <= 0)
                return originalMp3Bytes;

            int totalFramesSize = 0;
            for (int i = 0; i < frames.Count; i++)
                totalFramesSize += frames[i].Length;

            byte[] result = new byte[10 + totalFramesSize + audioLength];

            // ID3v2.3.0 header
            result[0] = (byte)'I';
            result[1] = (byte)'D';
            result[2] = (byte)'3';
            result[3] = 0x03; // Major version 3
            result[4] = 0x00; // Revision 0
            result[5] = 0x00; // Flags
            WriteSynchsafeInt32(result, 6, totalFramesSize);

            int cursor = 10;
            for (int i = 0; i < frames.Count; i++)
            {
                Buffer.BlockCopy(frames[i], 0, result, cursor, frames[i].Length);
                cursor += frames[i].Length;
            }

            Buffer.BlockCopy(originalMp3Bytes, audioOffset, result, cursor, audioLength);
            return result;
        }

        public static string DetectMimeType(byte[] data)
        {
            if (data != null && data.Length >= 12)
            {
                if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                    return "image/png";

                if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38)
                    return "image/gif";

                if (data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                    data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                    return "image/webp";
            }

            return "image/jpeg";
        }

        private static int GetAudioPayloadOffset(byte[] data)
        {
            if (data.Length < 10)
                return 0;

            if (data[0] == (byte)'I' && data[1] == (byte)'D' && data[2] == (byte)'3' &&
                data[3] < 0xFF && data[4] < 0xFF &&
                data[6] < 0x80 && data[7] < 0x80 && data[8] < 0x80 && data[9] < 0x80)
            {
                int tagSize = ((data[6] & 0x7F) << 21)
                            | ((data[7] & 0x7F) << 14)
                            | ((data[8] & 0x7F) << 7)
                            | (data[9] & 0x7F);

                bool hasFooter = (data[5] & 0x10) != 0;
                int offset = 10 + tagSize + (hasFooter ? 10 : 0);
                if (offset > 0 && offset < data.Length)
                    return offset;
            }

            return 0;
        }

        private static byte[] BuildTextFrame(string frameId, string value)
        {
            byte[] textBytes = Utf16LeWithBom.GetBytes(value);
            byte[] payload = new byte[1 + textBytes.Length];
            payload[0] = 0x01; // UTF-16 with BOM
            Buffer.BlockCopy(textBytes, 0, payload, 1, textBytes.Length);
            return WrapFrame(frameId, payload);
        }

        private static byte[] BuildApicFrame(byte[] imageBytes, string mimeType)
        {
            byte[] mimeBytes = Encoding.ASCII.GetBytes(mimeType);
            // [encoding=0x00 (ISO-8859-1)][mime][0x00][pictureType=0x03 FrontCover][desc="" + 0x00][imageBytes]
            byte[] payload = new byte[1 + mimeBytes.Length + 1 + 1 + 1 + imageBytes.Length];
            int pos = 0;
            payload[pos++] = 0x00;
            Buffer.BlockCopy(mimeBytes, 0, payload, pos, mimeBytes.Length);
            pos += mimeBytes.Length;
            payload[pos++] = 0x00;
            payload[pos++] = 0x03; // Cover (front)
            payload[pos++] = 0x00; // Empty description null terminator
            Buffer.BlockCopy(imageBytes, 0, payload, pos, imageBytes.Length);

            return WrapFrame("APIC", payload);
        }

        private static byte[] WrapFrame(string frameId, byte[] payload)
        {
            byte[] idBytes = Encoding.ASCII.GetBytes(frameId);
            byte[] frame = new byte[10 + payload.Length];
            Buffer.BlockCopy(idBytes, 0, frame, 0, 4);
            WriteBigEndianInt32(frame, 4, payload.Length);
            frame[8] = 0x00;
            frame[9] = 0x00;
            Buffer.BlockCopy(payload, 0, frame, 10, payload.Length);
            return frame;
        }

        private static void WriteBigEndianInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)((value >> 24) & 0xFF);
            buffer[offset + 1] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 3] = (byte)(value & 0xFF);
        }

        private static void WriteSynchsafeInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)((value >> 21) & 0x7F);
            buffer[offset + 1] = (byte)((value >> 14) & 0x7F);
            buffer[offset + 2] = (byte)((value >> 7) & 0x7F);
            buffer[offset + 3] = (byte)(value & 0x7F);
        }
    }
}
