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
	public class XmlColor
	{
		private Color m_value = Color.Empty;

		[XmlText]
		public string Default
		{
			get
			{
				return m_value.ToString();
			}
			set
			{
				StringColorConverter stringColorConverter = new StringColorConverter();
				m_value = (Color)stringColorConverter.ConvertFromString(value);
			}
		}

		public XmlColor()
		{
		}

		public XmlColor(Color source)
		{
			m_value = source;
		}

		public static implicit operator Color(XmlColor xc)
		{
			return xc?.m_value ?? default(Color);
		}

		public static implicit operator XmlColor(Color c)
		{
			if (!(c == default(Color)))
			{
				return new XmlColor(c);
			}
			return null;
		}
	}
}
