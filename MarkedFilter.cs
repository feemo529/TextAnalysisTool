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
	internal sealed class MarkedFilter : Filter
	{
		public int Marker { get; private set; }

		public override string FilterType => "[#]";

		public override string FilterPattern => (Marker + 1).ToString();

		public MarkedFilter(bool enabled, bool excluding, Color foreColor, Color backColor, int marker)
			: this(enabled, excluding, foreColor, backColor, marker, string.Empty)
		{
		}

		public MarkedFilter(bool enabled, bool excluding, Color foreColor, Color backColor, int marker, string description)
			: base(enabled, excluding, foreColor, backColor, description)
		{
			Marker = marker;
		}

		public override bool Accepts(LineCollection lineCollection, int lineNumber)
		{
			return lineCollection.IsLineMarkedBy(lineNumber, Marker);
		}

		public override bool MarkersChanged(int marker)
		{
			bool result = false;
			if (marker == Marker)
			{
				m_filteredLines = null;
				result = base.Enabled;
			}
			return result;
		}
	}
}
