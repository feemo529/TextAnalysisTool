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


namespace ToolBox
{
	internal sealed class WorkItemRunner
	{
		private int m_pendingItems;

		public void RunWorkItemsToCompletion(IEnumerable waitCallbacks)
		{
			lock (this)
			{
				foreach (WaitCallback waitCallback in waitCallbacks)
				{
					if (ThreadPool.QueueUserWorkItem(RunWorkItem, waitCallback))
					{
						m_pendingItems++;
						continue;
					}
					throw new Exception();
				}
				if (0 < m_pendingItems)
				{
					Monitor.Wait(this);
				}
			}
		}

		private void RunWorkItem(object state)
		{
			((WaitCallback)state)(null);
			lock (this)
			{
				m_pendingItems--;
				if (m_pendingItems == 0)
				{
					Monitor.Pulse(this);
				}
			}
		}
	}
}
