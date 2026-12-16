using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HubeSoft.FastDelete
{
    /// <summary>
    /// Aufrufe der NT-Schnittstelle (ntdll). Sie erlauben das Öffnen <b>relativ zu einem offenen
    /// Ordner-Handle</b>: Windows muss dann nicht für jede Datei den kompletten Pfad durch alle Ebenen
    /// auflösen und prüfen – das ist der Hauptgrund, warum HS-FastDelete schneller ist als DeleteFile.
    /// </summary>
    internal static unsafe class Nt
    {
        // Zugriffsrechte
        public const uint Delete = 0x00010000;
        public const uint Synchronize = 0x00100000;
        public const uint FileListDirectory = 0x0001;
        public const uint FileReadAttributes = 0x0080;
        public const uint FileWriteAttributes = 0x0100;

        public const uint ShareAll = 0x7;   // READ | WRITE | DELETE

        // Öffnungsoptionen
        public const uint FileDirectoryFile = 0x00000001;
        public const uint FileSynchronousIoNonAlert = 0x00000020;
        public const uint FileNonDirectoryFile = 0x00000040;
        public const uint FileDeleteOnClose = 0x00001000;
        public const uint FileOpenForBackupIntent = 0x00004000;
        public const uint FileOpenReparsePoint = 0x00200000;

        public const uint ObjCaseInsensitive = 0x40;

        // Informationsklassen
        public const int FileBasicInformation = 4;
        public const int FileDispositionInformation = 13;
        public const int FileDispositionInformationEx = 64;
        public const int FileFullDirectoryInformation = 2;

        // FILE_DISPOSITION_INFORMATION_EX.Flags
        public const uint DispositionDelete = 0x1;
        public const uint DispositionPosixSemantics = 0x2;
        public const uint DispositionIgnoreReadonly = 0x10;

        // Dateiattribute
        public const uint AttrReadOnly = 0x1;
        public const uint AttrDirectory = 0x10;
        public const uint AttrReparsePoint = 0x400;
        public const uint AttrNormal = 0x80;

        // NTSTATUS
        public const int StatusSuccess = 0;
        public const int StatusNoMoreFiles = unchecked((int)0x80000006);
        public const int StatusInvalidParameter = unchecked((int)0xC000000D);
        public const int StatusNotSupported = unchecked((int)0xC00000BB);
        public const int StatusInvalidInfoClass = unchecked((int)0xC0000003);
        public const int StatusNotImplemented = unchecked((int)0xC0000002);
        public const int StatusCannotDelete = unchecked((int)0xC0000121);
        public const int StatusAccessDenied = unchecked((int)0xC0000022);
        public const int StatusSharingViolation = unchecked((int)0xC0000043);
        public const int StatusDeletePending = unchecked((int)0xC0000056);
        public const int StatusDirectoryNotEmpty = unchecked((int)0xC0000101);
        public const int StatusObjectNameNotFound = unchecked((int)0xC0000034);
        public const int StatusObjectPathNotFound = unchecked((int)0xC000003A);
        public const int StatusFileIsADirectory = unchecked((int)0xC00000BA);
        public const int StatusNotADirectory = unchecked((int)0xC0000103);

        /// <summary>
        /// Meldungen eines überlasteten Servers (z. B. NAS mit vielen gleichzeitigen Anfragen):
        /// kein echter Fehler des Elements – nach kurzer Pause erneut versuchen.
        /// </summary>
        public static bool IsServerBusy(int status)
        {
            switch (unchecked((uint)status))
            {
                case 0xC0000001:   // STATUS_UNSUCCESSFUL (Samba-Server bei Überlast)
                case 0xC000009A:   // STATUS_INSUFFICIENT_RESOURCES
                case 0xC0000205:   // STATUS_INSUFF_SERVER_RESOURCES
                case 0xC00000D0:   // STATUS_REQUEST_NOT_ACCEPTED
                case 0xC000011F:   // STATUS_TOO_MANY_OPENED_FILES
                case 0xC00000C4:   // STATUS_UNEXPECTED_NETWORK_ERROR
                case 0xC000020C:   // STATUS_CONNECTION_DISCONNECTED
                    return true;
                default:
                    return false;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct UnicodeString
        {
            public ushort Length;
            public ushort MaximumLength;
            public char* Buffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ObjectAttributes
        {
            public int Length;
            public IntPtr RootDirectory;
            public UnicodeString* ObjectName;
            public uint Attributes;
            public IntPtr SecurityDescriptor;
            public IntPtr SecurityQualityOfService;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct IoStatusBlock
        {
            public IntPtr Status;
            public IntPtr Information;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct FileBasicInfo
        {
            public long CreationTime, LastAccessTime, LastWriteTime, ChangeTime;
            public uint FileAttributes;
        }

        [DllImport("ntdll.dll")]
        public static extern int NtOpenFile(out IntPtr handle, uint access, ObjectAttributes* attributes,
            out IoStatusBlock ioStatus, uint shareAccess, uint openOptions);

        [DllImport("ntdll.dll")]
        public static extern int NtQueryDirectoryFile(IntPtr handle, IntPtr evt, IntPtr apcRoutine, IntPtr apcContext,
            out IoStatusBlock ioStatus, void* buffer, uint length, int infoClass, byte returnSingleEntry,
            UnicodeString* fileName, byte restartScan);

        [DllImport("ntdll.dll")]
        public static extern int NtSetInformationFile(IntPtr handle, out IoStatusBlock ioStatus, void* info, uint length, int infoClass);

        [DllImport("ntdll.dll")]
        public static extern int NtClose(IntPtr handle);

        [DllImport("ntdll.dll")]
        public static extern int RtlNtStatusToDosError(int status);

        /// <summary>
        /// Öffnet <paramref name="name"/> – mit <paramref name="root"/> relativ zu diesem Ordner,
        /// sonst als vollständiger NT-Pfad (\??\C:\…).
        /// </summary>
        public static int Open(IntPtr root, string name, uint access, uint options, out IntPtr handle)
        {
            fixed (char* p = name)
            {
                var us = new UnicodeString { Buffer = p, Length = (ushort)(name.Length * 2), MaximumLength = (ushort)(name.Length * 2) };
                var oa = new ObjectAttributes
                {
                    Length = sizeof(ObjectAttributes),
                    RootDirectory = root,
                    ObjectName = &us,
                    Attributes = ObjCaseInsensitive
                };
                // bewusst ohne FILE_OPEN_FOR_BACKUP_INTENT: kostet je Öffnen eine Privilegienprüfung (~10 % langsamer, gemessen)
                return NtOpenFile(out handle, access, &oa, out _, ShareAll, options);
            }
        }

        /// <summary>Markiert das geöffnete Element zum Löschen – mit POSIX-Semantik verschwindet der Name sofort.</summary>
        public static int SetDeleteEx(IntPtr handle, uint flags)
        {
            uint f = flags;
            return NtSetInformationFile(handle, out _, &f, sizeof(uint), FileDispositionInformationEx);
        }

        /// <summary>Klassisches Löschkennzeichen (für Dateisysteme ohne FileDispositionInformationEx, z. B. FAT).</summary>
        public static int SetDelete(IntPtr handle)
        {
            byte b = 1;
            return NtSetInformationFile(handle, out _, &b, 1, FileDispositionInformation);
        }

        /// <summary>Setzt nur die Attribute (z. B. um den Schreibschutz aufzuheben); Zeiten bleiben unverändert (0).</summary>
        public static int SetAttributes(IntPtr handle, uint attributes)
        {
            var info = new FileBasicInfo { FileAttributes = attributes == 0 ? AttrNormal : attributes };
            return NtSetInformationFile(handle, out _, &info, (uint)sizeof(FileBasicInfo), FileBasicInformation);
        }

        /// <summary>Fehlertext von Windows (in der Windows-Sprache) zu einem NTSTATUS.</summary>
        public static string Message(int status)
        {
            int win32 = RtlNtStatusToDosError(status);
            string text = new Win32Exception(win32).Message.Trim();
            return string.IsNullOrEmpty(text) ? Texte.F("Err_Status", status.ToString("X8")) : text;
        }

        /// <summary>
        /// Wandelt einen Windows-Pfad in einen NT-Pfad: C:\x → \??\C:\x, \\server\freigabe → \??\UNC\server\freigabe.
        /// So gelten weder die 260-Zeichen-Grenze noch die Win32-Namensumformung (Leerzeichen/Punkte am Ende).
        /// </summary>
        public static string NtPath(string fullPath)
        {
            if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\??\UNC\" + fullPath.Substring(8);
            if (fullPath.StartsWith(@"\\?\") || fullPath.StartsWith(@"\\.\")) return @"\??\" + fullPath.Substring(4);
            if (fullPath.StartsWith(@"\\")) return @"\??\UNC\" + fullPath.Substring(2);
            return @"\??\" + fullPath;
        }

        /// <summary>Microsoft-Kennzeichen „Name Surrogate“: Der Reparse-Point verweist auf ein anderes Ziel (Junction, Symlink …).</summary>
        public static bool IsNameSurrogate(uint reparseTag) => (reparseTag & 0x20000000) != 0;
    }

    internal static class Kernel32
    {
        public const uint DriveRemovable = 2, DriveFixed = 3, DriveRemote = 4, DriveCdRom = 5, DriveRamDisk = 6;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetDriveTypeW")]
        public static extern uint GetDriveType(string rootPath);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetVolumePathNameW")]
        public static extern bool GetVolumePathName(string fileName, [Out] char[] volumePathName, int bufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetVolumeNameForVolumeMountPointW")]
        public static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, [Out] char[] volumeName, int bufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetVolumeInformationW")]
        public static extern bool GetVolumeInformation(string rootPath, [Out] char[] volumeName, int volumeNameSize,
            out uint serialNumber, out uint maxComponentLength, out uint fileSystemFlags, [Out] char[] fileSystemName, int fileSystemNameSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "DeleteFileW")]
        public static extern bool DeleteFile(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "MoveFileExW")]
        public static extern bool MoveFileEx(string existing, string target, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "GetFileAttributesW")]
        public static extern uint GetFileAttributes(string path);

        public const uint InvalidFileAttributes = 0xFFFFFFFF;
    }
}
