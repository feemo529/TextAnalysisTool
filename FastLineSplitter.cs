using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Text;

namespace TextAnalysisTool.NET
{
	/// <summary>
	/// SIMD-accelerated line break detector and file loader.
	/// Inspired by Notepad4's approach: uses AVX2/SSE2 to scan 32/16 bytes
	/// at a time for CR and LF bytes, then extracts bitmasks to rapidly
	/// identify all line boundaries in a single pass.
	/// </summary>
	internal static class FastLineSplitter
	{
		/// <summary>
		/// Represents a line as a span within the original byte buffer.
		/// LineBreakType indicates whether the line ended with CR, LF, or CR+LF.
		/// </summary>
		internal readonly struct LineSpan
		{
			public readonly int Start;
			public readonly int Length;
			public readonly LineBreakType BreakType;

			public LineSpan(int start, int length, LineBreakType breakType)
			{
				Start = start;
				Length = length;
				BreakType = breakType;
			}
		}

		internal enum LineBreakType : byte
		{
			None = 0,   // Last line, no trailing break
			LF = 1,     // \n
			CR = 2,     // \r
			CRLF = 3    // \r\n
		}

		/// <summary>
		/// Minimum file size to use the fast path. Smaller files use the
		/// regular StreamReader path since the overhead isn't worth it.
		/// </summary>
		private const int MinFastPathSize = 4096;

		/// <summary>
		/// Maximum file size for the fast path (1 GB). Above this we fall
		/// back to the streaming path to avoid excessive memory usage.
		/// </summary>
		private const long MaxFastPathSize = 1L << 30; // 1 GB

		/// <summary>
		/// Number of lines to pre-allocate in the initial list. Avoids
		/// repeated resizing for typical log files.
		/// </summary>
		private const int EstimatedLineCount = 100000;

		/// <summary>
		/// SIMD chunk size for AVX2 (256-bit = 32 bytes).
		/// </summary>
		private const int Avx2ChunkSize = 32;

		/// <summary>
		/// SIMD chunk size for SSE2 (128-bit = 16 bytes).
		/// </summary>
		private const int Sse2ChunkSize = 16;

		/// <summary>
		/// Detects the encoding from the byte buffer by checking for BOM
		/// and optionally validating UTF-8.
		/// </summary>
		public static Encoding DetectEncoding(byte[] data, int length)
		{
			if (length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
				return Encoding.UTF8;

			if (length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
				return Encoding.BigEndianUnicode;

			if (length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
				return Encoding.Unicode;

			if (length >= 4 && data[0] == 0x00 && data[1] == 0x00 && data[2] == 0xFE && data[3] == 0xFF)
				return Encoding.GetEncoding("utf-32BE");

			if (length >= 4 && data[0] == 0xFF && data[1] == 0xFE && data[2] == 0x00 && data[3] == 0x00)
				return Encoding.UTF32;

			return null; // No BOM detected
		}

		/// <summary>
		/// Finds all line break positions in the byte buffer using SIMD.
		/// Uses AVX2 (32 bytes/iteration) when available, falls back to
		/// SSE2 (16 bytes/iteration), then to scalar.
		/// </summary>
		public static List<LineSpan> FindLines(byte[] data, int length)
		{
			var lines = new List<LineSpan>(EstimatedLineCount);

			if (Avx2.IsSupported)
			{
				FindLinesAvx2(data, length, lines);
			}
			else if (Sse2.IsSupported)
			{
				FindLinesSse2(data, length, lines);
			}
			else
			{
				FindLinesScalar(data, length, lines);
			}

			return lines;
		}

		/// <summary>
		/// AVX2 path: processes 32 bytes per iteration.
		/// Uses Vector256.Equals to compare against CR and LF,
		/// then ExtractMostSignificantBits to get a 32-bit mask of matches.
		/// </summary>
		private static unsafe void FindLinesAvx2(byte[] data, int length, List<LineSpan> lines)
		{
			var crVec = Vector256.Create((byte)'\r');
			var lfVec = Vector256.Create((byte)'\n');

			int lineStart = 0;
			int pos = 0;

			fixed (byte* pData = data)
			{
				byte* ptr = pData;
				byte* end = pData + length;
				byte* simdEnd = pData + (length - Avx2ChunkSize);

				// SIMD loop: scan 32 bytes at a time
				while (ptr <= simdEnd)
				{
					var chunk = Vector256.LoadUnsafe(ref *ptr);
					var crMatch = Vector256.Equals(chunk, crVec);
					var lfMatch = Vector256.Equals(chunk, lfVec);
					var combined = crMatch | lfMatch;
					uint mask = Vector256.ExtractMostSignificantBits(combined);

					// Process each match in the 32-bit mask
					while (mask != 0)
					{
						int bitIndex = BitOperations.TrailingZeroCount(mask);
						mask &= mask - 1; // Clear lowest set bit

						int matchPos = (int)(ptr - pData) + bitIndex;
						byte b = data[matchPos];

						// Determine line end and break type
						if (b == '\r')
						{
							if (matchPos + 1 < length && data[matchPos + 1] == '\n')
							{
								// CR+LF
								lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.CRLF));
								lineStart = matchPos + 2;
								// Skip the LF byte in the mask if it's in the current chunk
								int lfBit = bitIndex + 1;
								if (lfBit < Avx2ChunkSize)
									mask &= ~(1u << lfBit);
								pos = matchPos + 2;
							}
							else
							{
								// CR only
								lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.CR));
								lineStart = matchPos + 1;
								pos = matchPos + 1;
							}
						}
						else // '\n'
						{
							// LF only (CR+LF already handled above)
							if (matchPos > 0 && data[matchPos - 1] == '\r')
							{
								// Already handled as CR+LF, skip
								continue;
							}
							lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.LF));
							lineStart = matchPos + 1;
							pos = matchPos + 1;
						}
					}

					ptr += Avx2ChunkSize;
				}

				pos = (int)(ptr - pData);
			}

			// Process remaining bytes (scalar tail)
			ProcessScalarTail(data, length, ref pos, ref lineStart, lines);
		}

		/// <summary>
		/// SSE2 path: processes 16 bytes per iteration.
		/// </summary>
		private static unsafe void FindLinesSse2(byte[] data, int length, List<LineSpan> lines)
		{
			var crVec = Vector128.Create((byte)'\r');
			var lfVec = Vector128.Create((byte)'\n');

			int lineStart = 0;
			int pos = 0;

			fixed (byte* pData = data)
			{
				byte* ptr = pData;
				byte* end = pData + length;
				byte* simdEnd = pData + (length - Sse2ChunkSize);

				while (ptr <= simdEnd)
				{
					var chunk = Vector128.LoadUnsafe(ref *ptr);
					var crMatch = Vector128.Equals(chunk, crVec);
					var lfMatch = Vector128.Equals(chunk, lfVec);
					var combined = crMatch | lfMatch;
					uint mask = (uint)Vector128.ExtractMostSignificantBits(combined);

					while (mask != 0)
					{
						int bitIndex = BitOperations.TrailingZeroCount(mask);
						mask &= mask - 1;

						int matchPos = (int)(ptr - pData) + bitIndex;
						byte b = data[matchPos];

						if (b == '\r')
						{
							if (matchPos + 1 < length && data[matchPos + 1] == '\n')
							{
								lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.CRLF));
								lineStart = matchPos + 2;
								int lfBit = bitIndex + 1;
								if (lfBit < Sse2ChunkSize)
									mask &= ~(1u << lfBit);
							}
							else
							{
								lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.CR));
								lineStart = matchPos + 1;
							}
						}
						else
						{
							if (matchPos > 0 && data[matchPos - 1] == '\r')
								continue;
							lines.Add(new LineSpan(lineStart, matchPos - lineStart, LineBreakType.LF));
							lineStart = matchPos + 1;
						}
					}

					ptr += Sse2ChunkSize;
				}

				pos = (int)(ptr - pData);
			}

			ProcessScalarTail(data, length, ref pos, ref lineStart, lines);
		}

		/// <summary>
		/// Scalar path: uses bitmask-based fast skip for non-EOL characters.
		/// Characters > '\r' are skipped in bulk; only '\r', '\n', and chars
		/// below '\r' are checked individually.
		/// </summary>
		private static void FindLinesScalar(byte[] data, int length, List<LineSpan> lines)
		{
			int lineStart = 0;
			int pos = 0;
			ProcessScalarTail(data, length, ref pos, ref lineStart, lines);
		}

		/// <summary>
		/// Processes remaining bytes after the SIMD loop using a fast scalar path.
		/// Uses a bitmask trick: most bytes are > '\r' (13), so we can skip them
		/// in bulk. Only '\r' (13), '\n' (10), and bytes < 10 need checking.
		/// </summary>
		private static void ProcessScalarTail(byte[] data, int length, ref int pos, ref int lineStart, List<LineSpan> lines)
		{
			// Bitmask: bits 0-9 are set (for chars 0-9), bits 10-13 are clear (for \n, \r, etc.)
			// Bit 10 = '\n', Bit 13 = '\r'
			// mask = ((1 << '\r') - 1) ^ (1 << '\n') — but we need the inverse logic
			// We want to skip bytes where ch > '\r' (fast path)
			const uint skipMask = ((1u << '\r') - 1) ^ (1u << '\n');

			while (pos < length)
			{
				byte ch = data[pos];

				// Fast skip: most bytes are > '\r' (13)
				if (ch > '\r' || ((skipMask >> ch) & 1) != 0)
				{
					pos++;
					continue;
				}

				// Found a line break
				if (ch == '\r')
				{
					if (pos + 1 < length && data[pos + 1] == '\n')
					{
						lines.Add(new LineSpan(lineStart, pos - lineStart, LineBreakType.CRLF));
						lineStart = pos + 2;
						pos += 2;
					}
					else
					{
						lines.Add(new LineSpan(lineStart, pos - lineStart, LineBreakType.CR));
						lineStart = pos + 1;
						pos++;
					}
				}
				else // '\n'
				{
					if (pos > 0 && data[pos - 1] == '\r')
					{
						// Already handled as CR+LF
						pos++;
						continue;
					}
					lines.Add(new LineSpan(lineStart, pos - lineStart, LineBreakType.LF));
					lineStart = pos + 1;
					pos++;
				}
			}

			// Add the last line only if there is remaining content after the final line break.
			// If the file ends with a line break (lineStart == length), don't add an empty line.
			if (lineStart < length)
			{
				lines.Add(new LineSpan(lineStart, length - lineStart, LineBreakType.None));
			}
		}

		/// <summary>
		/// Decodes a line span to a string using the given encoding.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static string DecodeLine(byte[] data, LineSpan span, Encoding encoding)
		{
			if (span.Length == 0)
				return string.Empty;
			return encoding.GetString(data, span.Start, span.Length);
		}

		/// <summary>
		/// Checks if the fast path should be used for a given file size.
		/// </summary>
		public static bool ShouldUseFastPath(long fileSize)
		{
			return fileSize >= MinFastPathSize && fileSize <= MaxFastPathSize;
		}
	}
}