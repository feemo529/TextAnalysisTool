using System;
using System.CodeDom.Compiler;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Design;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Design;
using System.Windows.Forms.VisualStyles;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Win32;
using TextAnalysisTool.NET.Plugin;
using TextAnalysisTool.NET.Properties;
using ToolBox;


namespace TextAnalysisTool.NET
{
	internal sealed class LineCollection
	{
		internal struct Line
		{
			private static char[] stringBuffer = new char[0];

			private byte m_marks;

			/// <summary>
			/// The decoded string. Null for lazy-loaded lines that haven't been
			/// decoded yet. Access via EnsureDecoded() or through LineCollection
			/// methods that trigger lazy decode.
			/// </summary>
			internal string _text;

			/// <summary>
			/// Character count of the line. For lazy lines, this is an
			/// approximation (byte length) until first decode. For ASCII
			/// text this is exact; for UTF-8 multi-byte it overestimates.
			/// </summary>
			internal int _charLength;

			/// <summary>
			/// Number of tab characters. Pre-computed from byte scan for
			/// lazy lines, or from Text.Count('\t') for eager lines.
			/// </summary>
			internal int _tabCount;

			/// <summary>
			/// Offset in the raw byte buffer. Only valid for lazy-loaded lines.
			/// 0 for eagerly-loaded lines.
			/// </summary>
			internal int _byteOffset;

			/// <summary>
			/// Length in bytes in the raw byte buffer. Only valid for lazy-loaded
			/// lines. 0 for eagerly-loaded lines.
			/// </summary>
			internal int _byteLength;

			/// <summary>
			/// Returns the decoded text. For lazy lines that haven't been decoded,
			/// returns empty string. Use LineCollection.GetLineText() to ensure
			/// lazy decode is triggered.
			/// </summary>
			public string Text
			{
				get => _text ?? string.Empty;
				private set => _text = value;
			}

			public int Length => _charLength + _tabCount * (Settings.TabSize - 1);

			public bool MarkedByAny => m_marks > 0;

			public int Initialize(string text)
			{
				Text = text;
				_charLength = text.Length;
				return RefreshLength();
			}

			/// <summary>
			/// Fast initialization that bypasses the Text.Count('\t') scan.
			/// Tab count is pre-computed from the raw byte buffer.
			/// </summary>
			public int InitializeFast(string text, int tabCount)
			{
				Text = text;
				_charLength = text.Length;
				_tabCount = tabCount;
				return Length;
			}

			/// <summary>
			/// Lazy initialization: stores byte offsets without decoding the
			/// string. The string will be decoded on first access via
			/// LineCollection.EnsureDecoded().
			/// </summary>
			public int InitializeLazy(int byteOffset, int byteLength, int charLength, int tabCount)
			{
				_byteOffset = byteOffset;
				_byteLength = byteLength;
				_charLength = charLength;
				_tabCount = tabCount;
				_text = null; // Not decoded yet
				return Length;
			}

			public int RefreshLength()
			{
				// For lazy lines, tab count is already known from byte scan.
				// For eager lines, count from the string.
				if (_text == null)
				{
					// Lazy line: tab count is pre-computed, Length uses current TabSize
					return Length;
				}
				_tabCount = ((Settings.TabSize != 1) ? _text.Count('\t') : 0);
				return Length;
			}

			/// <summary>
			/// Returns true if this line needs lazy decoding (has byte offsets
			/// but hasn't been decoded yet).
			/// </summary>
			public bool NeedsDecode => _text == null && _byteLength > 0;

			public bool MarkedBy(int i)
			{
				return ((1 << i) & m_marks) != 0;
			}

			public void ToggleMark(int i)
			{
				m_marks ^= (byte)(1 << i);
			}

			private int WritePaddedLineNumberToCharArray(int lineNumber, int numberDigits, char[] output)
			{
				int num = (int)Math.Floor(Math.Log10(lineNumber) + 1.0);
				int num2 = numberDigits - num;
				int num3 = 0;
				while (num3 < num2)
				{
					output[num3++] = ' ';
				}
				while (num3 < numberDigits)
				{
					int num4 = num2 + numberDigits - num3++ - 1;
					output[num4] = (char)(48 + lineNumber % 10);
					lineNumber /= 10;
				}
				return num3;
			}

			private int WriteMarkersToCharArray(char[] output, int startIndex)
			{
				byte b = 1;
				for (int i = 0; i < 8; i++)
				{
					output[startIndex] = (((b & m_marks) != 0) ? ((char)(49 + i)) : '.');
					startIndex++;
					b <<= 1;
				}
				return startIndex;
			}

			public string GetMetadata(int lineNumber, int numberDigits, bool includeMarkers)
			{
				char[] array = new char[numberDigits + (includeMarkers ? 9 : 0)];
				int startIndex = WritePaddedLineNumberToCharArray(lineNumber, numberDigits, array);
				if (includeMarkers)
				{
					array[startIndex++] = ' ';
					startIndex = WriteMarkersToCharArray(array, startIndex);
				}
				return new string(array);
			}

			public string ToString(int lineNumber, int numberDigits, bool includeMarkers)
			{
				bool flag = numberDigits > 0;
				int num = numberDigits + (flag ? 1 : 0) + (includeMarkers ? 9 : 0) + Length;
				if (stringBuffer.Length < num)
				{
					stringBuffer = new char[num];
				}
				int num2 = 0;
				if (flag)
				{
					num2 = WritePaddedLineNumberToCharArray(lineNumber, numberDigits, stringBuffer);
					stringBuffer[num2++] = ' ';
				}
				if (includeMarkers)
				{
					num2 = WriteMarkersToCharArray(stringBuffer, num2);
					stringBuffer[num2++] = ' ';
				}
				for (int i = 0; i < Text.Length; i++)
				{
					char c = Text[i];
					switch (c)
					{
					case '\t':
					{
						c = ' ';
						for (int j = 0; j < Settings.TabSize - 1; j++)
						{
							stringBuffer[num2] = c;
							num2++;
						}
						break;
					}
					case '\u0084':
						c = '\ufffd';
						break;
					}
					stringBuffer[num2] = c;
					num2++;
				}
				return new string(stringBuffer, 0, num2);
			}

			public static int DisplayWidthFromLineLength(int maxLineNumber, int maxLineLength)
			{
				int num = 0;
				do
				{
					num++;
					maxLineNumber /= 10;
				}
				while (0 < maxLineNumber);
				return num + 1 + 8 + 1 + maxLineLength;
			}
		}

		public const int maxMark = 8;

		private const int LINE_BITS_PER_CHUNK = 14;

		private readonly List<Line[]> m_lineChunks;

		private readonly int m_linesInChunks;

		private readonly int m_linesInCollection;

		private readonly BitArray m_members;

		private int m_maxDisplayWidth;

		private int[] m_lineNumbersInCollection;

		private static long m_markedLines;

		/// <summary>
		/// Raw byte buffer for lazy decoding. Only set when the fast
		/// constructor is used. Lines store byte offsets into this buffer.
		/// </summary>
		private byte[] _rawData;

		/// <summary>
		/// Encoding used for lazy decoding. Only set when the fast
		/// constructor is used.
		/// </summary>
		private Encoding _rawEncoding;

		public int Count => m_linesInCollection;

		public int MaxDisplayWidth => m_maxDisplayWidth;

		public static bool MarkersInUse => m_markedLines > 0;

		public int[] LineNumbersInCollection
		{
			get
			{
				if (m_lineNumbersInCollection == null)
				{
					m_lineNumbersInCollection = new int[m_linesInCollection];
					int num = 0;
					int num2 = 1;
					while (num < m_linesInCollection)
					{
						if (m_members[num2])
						{
							m_lineNumbersInCollection[num] = num2;
							num++;
						}
						num2++;
					}
				}
				return m_lineNumbersInCollection;
			}
		}

		public LineCollection()
		{
			m_lineChunks = new List<Line[]>();
			m_members = new BitArray(0, defaultValue: false);
		}

		public LineCollection(TextReader reader)
		{
			m_lineChunks = new List<Line[]>();
			Line[] array = new Line[16384];
			m_lineChunks.Add(array);
			int num = 1;
			int num2 = 0;
			string text;
			while ((text = reader.ReadLine()) != null)
			{
				if (array.Length <= num)
				{
					array = new Line[16384];
					m_lineChunks.Add(array);
					num = 0;
				}
				num2 = Math.Max(num2, array[num].Initialize(text));
				num++;
			}
			int num3 = (m_lineChunks.Count - 1) * 16384 + num;
			m_members = new BitArray(num3, defaultValue: true);
			m_linesInChunks = num3 - 1;
			m_linesInCollection = m_linesInChunks;
			m_maxDisplayWidth = Line.DisplayWidthFromLineLength(m_linesInChunks, num2);
		}

		/// <summary>
		/// Fast constructor using SIMD line detection + lazy decoding.
		/// Phase 1: SIMD finds all line breaks (single-threaded).
		/// Phase 2: Parallel pre-compute tab counts and byte lengths.
		/// No string decoding happens here — lines are decoded on demand
		/// when first accessed via GetLineText() or GetLineDisplayString().
		/// </summary>
		public LineCollection(byte[] data, int length, Encoding encoding)
		{
			var swTotal = Stopwatch.StartNew();
			var sw = Stopwatch.StartNew();

			// Phase 1: SIMD line break detection
			var lineSpans = FastLineSplitter.FindLines(data, length);
			long tFindLines = sw.ElapsedMilliseconds;
			sw.Restart();

			int totalLines = lineSpans.Count;
			int chunkCount = (totalLines + 16383) / 16384;

			// Pre-allocate all chunks
			m_lineChunks = new List<Line[]>(chunkCount);
			for (int c = 0; c < chunkCount; c++)
			{
				int chunkSize = Math.Min(16384, totalLines - c * 16384);
				m_lineChunks.Add(new Line[chunkSize]);
			}

			// Store raw data and encoding for lazy decoding
			_rawData = data;
			_rawEncoding = encoding;

			long tAlloc = sw.ElapsedMilliseconds;
			sw.Restart();

			// Phase 2: Parallel pre-compute tab counts and byte lengths.
			// No string decoding! Just scan byte buffer for tabs and record
			// byte offsets. This is ~10x faster than full decode.
			int maxLength = 0;
			int tabSize = Settings.TabSize;
			bool needTabCount = tabSize != 1;
			object lockObj = new object();

			var partitioner = Partitioner.Create(0, totalLines);
			Parallel.ForEach(partitioner, () => 0, (range, state, localMax) =>
			{
				for (int i = range.Item1; i < range.Item2; i++)
				{
					var span = lineSpans[i];
					int byteLen = span.Length;

					// Count tabs from byte data (avoids string decode)
					int tabCount = 0;
					if (needTabCount && byteLen > 0)
					{
						int end = span.Start + byteLen;
						for (int j = span.Start; j < end; j++)
						{
							if (data[j] == (byte)'\t') tabCount++;
						}
					}

					int chunkIdx = i >> 14;
					int lineIdx = i & 0x3FFF;

					// Lazy init: store byte offsets, no string decode
					m_lineChunks[chunkIdx][lineIdx].InitializeLazy(
						span.Start, byteLen, byteLen, tabCount);

					localMax = Math.Max(localMax, byteLen + tabCount * (tabSize - 1));
				}
				return localMax;
			},
			localMax =>
			{
				lock (lockObj)
				{
					if (localMax > maxLength) maxLength = localMax;
				}
			});

			long tLazyInit = sw.ElapsedMilliseconds;
			sw.Restart();

			// Phase 3: Finalize metadata
			m_members = new BitArray(totalLines, defaultValue: true);
			m_linesInChunks = totalLines - 1;
			m_linesInCollection = m_linesInChunks;
			m_maxDisplayWidth = Line.DisplayWidthFromLineLength(m_linesInChunks, maxLength);

			// Pre-compute LineNumbersInCollection
			m_lineNumbersInCollection = new int[m_linesInCollection];
			for (int i = 0; i < m_linesInCollection; i++)
			{
				m_lineNumbersInCollection[i] = i + 1;
			}

			long tFinalize = sw.ElapsedMilliseconds;

			Debug.WriteLine("LineCollection(lazy): {0} lines | FindLines={1}ms Alloc={2}ms LazyInit={3}ms Finalize={4}ms Total={5}ms",
				totalLines, tFindLines, tAlloc, tLazyInit, tFinalize, swTotal.ElapsedMilliseconds);

			try
			{
				File.AppendAllText(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "load_timing.log"),
					string.Format("  LineCollection(lazy): FindLines={0}ms Alloc={1}ms LazyInit={2}ms Finalize={3}ms Total={4}ms{5}",
						tFindLines, tAlloc, tLazyInit, tFinalize, swTotal.ElapsedMilliseconds, Environment.NewLine));
			}
			catch { }
		}

		/// <summary>
		/// Ensures a line's text is decoded. Called automatically by
		/// GetLineText() and GetLineDisplayString(). After this call,
		/// the line's Text property returns the actual string.
		/// </summary>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		private void EnsureDecoded(int lineNumber)
		{
			ref var line = ref m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF];
			if (line._text == null && _rawData != null && line._byteLength > 0)
			{
				line._text = _rawEncoding.GetString(_rawData, line._byteOffset, line._byteLength);
				// Fix char length to exact value after decode
				line._charLength = line._text.Length;
			}
		}

		/// <summary>
		/// Pre-decodes a range of lines so the first paint is instant.
		/// Call this for the first visible page after data loading.
		/// </summary>
		public void PreDecodeLines(int startLine, int count)
		{
			if (_rawData == null || _rawEncoding == null)
				return;
			int endLine = Math.Min(startLine + count, m_linesInCollection);
			for (int i = startLine; i < endLine; i++)
			{
				EnsureDecoded(i);
			}
		}

		public LineCollection(LineCollection originalLines, Filter filter)
		{
			m_lineChunks = originalLines.m_lineChunks;
			m_linesInChunks = originalLines.m_linesInChunks;
			m_members = new BitArray(originalLines.m_members.Length, defaultValue: false);
			// Share lazy decode resources
			_rawData = originalLines._rawData;
			_rawEncoding = originalLines._rawEncoding;
			for (int i = 1; i <= m_linesInChunks; i++)
			{
				if (filter.Accepts(originalLines, i))
				{
					m_members[i] = true;
					m_linesInCollection++;
				}
			}
			m_maxDisplayWidth = -1;
		}

		public LineCollection(LineCollection originalLines, IEnumerable filters)
		{
			m_lineChunks = originalLines.m_lineChunks;
			m_linesInChunks = originalLines.m_linesInChunks;
			m_members = new BitArray(originalLines.m_members.Length, defaultValue: false);
			// Share lazy decode resources
			_rawData = originalLines._rawData;
			_rawEncoding = originalLines._rawEncoding;
			BitArray bitArray = new BitArray(m_members.Length, defaultValue: false);
			bool flag = false;
			bool flag2 = false;
			foreach (Filter filter in filters)
			{
				if (filter.Enabled)
				{
					if (filter.Excluding)
					{
						bitArray.Or(filter.FilteredLines.m_members);
						flag2 = true;
					}
					else
					{
						m_members.Or(filter.FilteredLines.m_members);
						flag = true;
					}
				}
			}
			if (flag || flag2)
			{
				if (!flag)
				{
					m_members.SetAll(value: true);
				}
				if (flag2)
				{
					m_members.And(bitArray.Not());
				}
				int num = 0;
				for (int i = 1; i <= m_linesInChunks; i++)
				{
					if (m_members[i])
					{
						m_linesInCollection++;
						num = Math.Max(num, m_lineChunks[i >> 14][i & 0x3FFF].Length);
					}
				}
				m_maxDisplayWidth = Line.DisplayWidthFromLineLength(m_linesInChunks, num);
			}
			else
			{
				m_members = originalLines.m_members;
				m_linesInCollection = originalLines.m_linesInCollection;
				m_maxDisplayWidth = originalLines.m_maxDisplayWidth;
			}
		}

		public bool IsLineNumberValid(int number)
		{
			if (1 <= number)
			{
				return number <= m_linesInChunks;
			}
			return false;
		}

		public bool IsLineNumberInCollection(int number)
		{
			try
			{
				return IsLineNumberValid(number) && number < m_members.Count && m_members[number];
			}
			catch (ArgumentOutOfRangeException)
			{
				return false;
			}
		}

		/// <summary>
		/// Gets the decoded text for a line. Triggers lazy decode if the
		/// line hasn't been decoded yet.
		/// </summary>
		public string GetLineText(int lineNumber)
		{
			EnsureDecoded(lineNumber);
			return m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF]._text ?? string.Empty;
		}

		/// <summary>
		/// Gets the formatted display string for a line. Triggers lazy
		/// decode if the line hasn't been decoded yet.
		/// </summary>
		public string GetLineDisplayString(int lineNumber, int numberDigits, bool includeMarkers)
		{
			EnsureDecoded(lineNumber);
			return m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].ToString(lineNumber, numberDigits, includeMarkers);
		}

		public string GetLineMetaDataString(int lineNumber, int numberDigits, bool includeMarkers)
		{
			return m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].GetMetadata(lineNumber, numberDigits, includeMarkers);
		}

		public bool IsLineMarkedBy(int lineNumber, int marker)
		{
			return m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].MarkedBy(marker);
		}

		public void LineToggleMark(int lineNumber, int marker)
		{
			bool markedByAny = m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].MarkedByAny;
			m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].ToggleMark(marker);
			bool markedByAny2 = m_lineChunks[lineNumber >> 14][lineNumber & 0x3FFF].MarkedByAny;
			if (!markedByAny && markedByAny2)
			{
				m_markedLines++;
			}
			else if (markedByAny && !markedByAny2)
			{
				m_markedLines--;
			}
		}

		public static void ResetMarkersInUse()
		{
			m_markedLines = 0L;
		}

		public void GetNextLineNumberInCollection(int number, out int previousLineNumber, out int nextLineNumber)
		{
			int num = 1;
			int num2 = Array.BinarySearch(LineNumbersInCollection, number);
			if (num2 < 0)
			{
				num2 = ~num2;
				num = 0;
			}
			int num3 = (num2 - 1 + m_linesInCollection) % m_linesInCollection;
			int num4 = (num2 + num) % m_linesInCollection;
			previousLineNumber = LineNumbersInCollection[num3];
			nextLineNumber = LineNumbersInCollection[num4];
		}

		public int GetNextMatchingLineNumberInCollection(int number, Filter find, bool reverse)
		{
			int result = -1;
			GetNextLineNumberInCollection(number, out var previousLineNumber, out var nextLineNumber);
			int indexOfLineNumber = GetIndexOfLineNumber(reverse ? previousLineNumber : nextLineNumber);
			int num = indexOfLineNumber;
			int num2 = ((!reverse) ? 1 : (-1));
			find.InitializeAccepts();
			do
			{
				if (find.Accepts(this, LineNumbersInCollection[num]) ^ find.Excluding)
				{
					result = LineNumbersInCollection[num];
					break;
				}
				num = (num + num2 + m_linesInCollection) % m_linesInCollection;
			}
			while (num != indexOfLineNumber);
			find.UninitializeAccepts();
			return result;
		}

		public int GetNearestLineNumberInCollection(int number)
		{
			int result = number;
			if (!IsLineNumberInCollection(number))
			{
				GetNextLineNumberInCollection(number, out var previousLineNumber, out var nextLineNumber);
				result = ((Math.Abs(previousLineNumber - number) <= Math.Abs(nextLineNumber - number)) ? previousLineNumber : nextLineNumber);
			}
			return result;
		}

		public int GetIndexOfLineNumber(int number)
		{
			return Array.BinarySearch(LineNumbersInCollection, number);
		}

		public void RefreshLinesLength()
		{
			int num = 0;
			for (int i = 1; i <= m_linesInChunks; i++)
			{
				num = Math.Max(num, m_lineChunks[i >> 14][i & 0x3FFF].RefreshLength());
			}
			m_maxDisplayWidth = Line.DisplayWidthFromLineLength(m_linesInChunks, num);
		}
	}
}