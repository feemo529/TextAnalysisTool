using System;
using System.CodeDom.Compiler;
using System.Collections;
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
	internal sealed class MatchesTextFilter : Filter
	{
		private readonly Regex m_regEx;

		private CompareInfo m_cultureInfo;

		public static RegexOptions DefaultRegexOptions => RegexOptions.Singleline;

		public string Text { get; private set; }

		public bool RegularExpression => m_regEx != null;

		public override string FilterType
		{
			get
			{
				if (m_regEx != null)
				{
					return "[R]";
				}
				return "";
			}
		}

		public override string FilterPattern => Text;

		public MatchesTextFilter(bool enabled, bool excluding, Color foreColor, Color backColor, string str, bool caseSensitive, bool usesRegularExpression)
			: this(enabled, excluding, foreColor, backColor, str, caseSensitive, usesRegularExpression, string.Empty)
		{
		}

		public MatchesTextFilter(bool enabled, bool excluding, Color foreColor, Color backColor, string str, bool caseSensitive, bool usesRegularExpression, string description)
			: base(enabled, excluding, foreColor, backColor, description)
		{
			Text = str;
			base.CaseSensitive = caseSensitive;
			m_regEx = (usesRegularExpression ? new Regex(str, (RegexOptions)((int)DefaultRegexOptions | ((!caseSensitive) ? 1 : 0))) : null);
		}

		public override void InitializeAccepts()
		{
			m_cultureInfo = CultureInfo.CurrentCulture.CompareInfo;
		}

		public override bool Accepts(LineCollection lineCollection, int lineNumber)
		{
			string lineText = lineCollection.GetLineText(lineNumber);
			if (m_regEx == null)
			{
				if (base.CaseSensitive)
				{
					return -1 != lineText.IndexOf(Text);
				}
				return -1 != m_cultureInfo.IndexOf(lineText, Text, CompareOptions.IgnoreCase);
			}
			return m_regEx.IsMatch(lineText);
		}
	}
}
