using System;
using System.Globalization;

namespace SAM.Shared
{
    internal enum Outcome { Failed, Verified, Skipped, Unconfirmed, SessionChanged, Cancelled, Unavailable }

    internal readonly struct BatchResult
    {
        public Outcome Status { get; }
        public int Count { get; }
        public BatchResult(Outcome status, int count = 0) { Status = status; Count = count; }

        public override string ToString() => Status + " " + Count.ToString(CultureInfo.InvariantCulture);

        public static BatchResult Parse(string line)
        {
            var fields = line?.Split(' ');
            if (fields?.Length != 2 || !Enum.TryParse(fields[0], out Outcome status) ||
                !Enum.IsDefined(typeof(Outcome), status) ||
                !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int count) ||
                (status == Outcome.Verified) != (count > 0)) throw new FormatException();
            return new BatchResult(status, count);
        }
    }
}
