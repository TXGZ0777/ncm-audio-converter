using System;

namespace NcmAudioConverter
{
    internal enum AudioKind { Unknown, Mp3, Flac, Aac, Ogg, Wav }
    internal enum ConversionStatus { Done, Skipped, Failed }

    internal sealed class ConversionOutcome
    {
        public ConversionStatus Status;
        public string OutputPath;
        public string Message;
    }

    internal sealed class NcmContainer
    {
        public long AudioOffset;
        public long AudioLength;
        public byte[] KeyBox;
        public string MetadataJson;
    }
}
