using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TextAnalysisTool.NET
{
	internal sealed class MemoryCleaner : IMessageFilter, IDisposable
	{
		[DllImport("psapi.dll", SetLastError = true)]
		private static extern bool EmptyWorkingSet(IntPtr hProcess);

		private readonly Timer m_timer;
		private DateTime m_lastActivity;
		private readonly int m_idleThresholdMs;
		private bool m_disposed;
		private DateTime m_lastCleanupTime = DateTime.MinValue;

		public event Action<long> MemoryCleaned;

		public DateTime LastCleanupTime => m_lastCleanupTime;

		private static readonly int[] ActivityMessages =
		{
			0x0100, // WM_KEYDOWN
			0x0104, // WM_SYSKEYDOWN
			0x0200, // WM_MOUSEMOVE
			0x0201, // WM_LBUTTONDOWN
			0x0202, // WM_LBUTTONUP
			0x0203, // WM_LBUTTONDBLCLK
			0x0204, // WM_RBUTTONDOWN
			0x0205, // WM_RBUTTONUP
			0x0206, // WM_RBUTTONDBLCLK
			0x0207, // WM_MBUTTONDOWN
			0x0208, // WM_MBUTTONUP
			0x0209, // WM_MBUTTONDBLCLK
			0x020A, // WM_MOUSEWHEEL
			0x020B, // WM_XBUTTONDOWN
			0x020C, // WM_XBUTTONUP
			0x020D, // WM_XBUTTONDBLCLK
		};

		public bool IsRunning => m_timer.Enabled;

		public MemoryCleaner(int idleThresholdMs = 10000, int checkIntervalMs = 1000)
		{
			m_idleThresholdMs = idleThresholdMs;
			m_lastActivity = DateTime.UtcNow;

			m_timer = new Timer
			{
				Interval = checkIntervalMs
			};
			m_timer.Tick += Timer_Tick;
		}

		public void Start()
		{
			if (m_disposed)
				return;

			m_lastActivity = DateTime.UtcNow;
			Application.AddMessageFilter(this);
			m_timer.Start();
			Debug.WriteLine("MemoryCleaner: started (idle threshold: {0}ms)", m_idleThresholdMs);
		}

		public void Stop()
		{
			m_timer.Stop();
			Application.RemoveMessageFilter(this);
			Debug.WriteLine("MemoryCleaner: stopped");
		}

		public bool PreFilterMessage(ref Message m)
		{
			foreach (int msg in ActivityMessages)
			{
				if (m.Msg == msg)
				{
					m_lastActivity = DateTime.UtcNow;
					return false;
				}
			}
			return false;
		}

		private void Timer_Tick(object sender, EventArgs e)
		{
			if (m_disposed)
				return;

			double idleMs = (DateTime.UtcNow - m_lastActivity).TotalMilliseconds;

			if (idleMs >= m_idleThresholdMs)
			{
				DoCleanup();
				m_lastActivity = DateTime.UtcNow;
			}
		}

		public void CleanNow()
		{
			m_lastActivity = DateTime.UtcNow;
			DoCleanup();
		}

		private void DoCleanup()
		{
			try
			{
				Process currentProcess = Process.GetCurrentProcess();
				currentProcess.Refresh();
				long before = currentProcess.WorkingSet64;

				// Force GC to free managed memory first
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();

				// EmptyWorkingSet: removes pages that can be paged out, keeps minimum working set
				EmptyWorkingSet(currentProcess.Handle);

				currentProcess.Refresh();
				long after = currentProcess.WorkingSet64;
				long freed = before - after;
				m_lastCleanupTime = DateTime.Now;

				Debug.WriteLine("MemoryCleaner: trimmed, before={0:N0}KB, after={1:N0}KB, freed={2:N0}KB",
					before / 1024, after / 1024, freed / 1024);

				MemoryCleaned?.Invoke(freed);
			}
			catch (Exception ex)
			{
				Debug.WriteLine("MemoryCleaner: cleanup failed - {0}", ex.Message);
			}
		}

		public void Dispose()
		{
			if (m_disposed)
				return;

			m_disposed = true;
			Stop();
			m_timer.Dispose();
		}
	}
}