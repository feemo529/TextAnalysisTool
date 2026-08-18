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
	public class ButtonDropDownMenu : Button
	{
		private bool m_menuIsOpened;

		private ContextMenuStrip m_contextMenu;

		public ContextMenuStrip DropDownMenu => m_contextMenu;

		public ButtonDropDownMenu(ContextMenuStrip dropDownMenu)
		{
			m_contextMenu = dropDownMenu;
			m_contextMenu.Closing += ContextMenu_Closing;
		}

		protected override void OnClick(EventArgs e)
		{
			if (DropDownMenu != null)
			{
				if (m_menuIsOpened)
				{
					m_menuIsOpened = false;
				}
				else
				{
					m_menuIsOpened = true;
					DropDownMenu.Show(base.Parent, new Point(base.Left, base.Bottom));
				}
			}
			base.OnClick(e);
		}

		private void ContextMenu_Closing(object sender, ToolStripDropDownClosingEventArgs e)
		{
			if (e.CloseReason != ToolStripDropDownCloseReason.AppClicked || !RectangleToScreen(base.ClientRectangle).Contains(Control.MousePosition))
			{
				m_menuIsOpened = false;
			}
		}
	}
}
