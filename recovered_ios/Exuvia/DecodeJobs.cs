using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Exuvia;

internal static class DecodeJobs
{
	private static readonly object gate = new object();

	private static readonly LinkedList<DecodeJob> queue = new LinkedList<DecodeJob>();

	private static readonly Queue<DecodeJob> done = new Queue<DecodeJob>();

	private static int urgent;

	private static int running;

	private static int threads;

	private static bool stop;

	internal static int MaxThreads = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 2));

	private const int IdleExitMs = 10000;

	internal static bool HasDone
	{
		get
		{
			lock (gate)
			{
				return done.Count > 0;
			}
		}
	}

	internal static int Outstanding
	{
		get
		{
			lock (gate)
			{
				return queue.Count + running;
			}
		}
	}

	internal static void Add(DecodeJob job)
	{
		lock (gate)
		{
			if (stop)
			{
				job.Problem = "мод завершает работу";
				done.Enqueue(job);
				return;
			}
			if (job.Urgent)
			{
				LinkedListNode<DecodeJob> linkedListNode = queue.First;
				for (int i = 0; i < urgent; i++)
				{
					if (linkedListNode == null)
					{
						break;
					}
					linkedListNode = linkedListNode.Next;
				}
				if (linkedListNode == null)
				{
					queue.AddLast(job);
				}
				else
				{
					queue.AddBefore(linkedListNode, job);
				}
				urgent++;
			}
			else
			{
				queue.AddLast(job);
			}
			if (threads < MaxThreads && threads < queue.Count + running)
			{
				threads++;
				Thread thread = new Thread(Work);
				thread.IsBackground = true;
				thread.Name = "Exuvia PNG";
				thread.Start();
			}
			Monitor.PulseAll(gate);
		}
	}

	internal static DecodeJob TakeDone()
	{
		lock (gate)
		{
			return (done.Count > 0) ? done.Dequeue() : null;
		}
	}

	internal static bool PumpOne()
	{
		DecodeJob decodeJob = TakeDone();
		if (decodeJob == null)
		{
			return false;
		}
		if (decodeJob.Done != null)
		{
			decodeJob.Done(decodeJob);
		}
		return true;
	}

	internal static List<DecodeJob> DropQueued(object owner)
	{
		lock (gate)
		{
			List<DecodeJob> list = new List<DecodeJob>();
			LinkedListNode<DecodeJob> linkedListNode = queue.First;
			while (linkedListNode != null)
			{
				LinkedListNode<DecodeJob>? next = linkedListNode.Next;
				if (owner == null || linkedListNode.Value.Owner == owner)
				{
					if (linkedListNode.Value.Urgent)
					{
						urgent--;
					}
					list.Add(linkedListNode.Value);
					queue.Remove(linkedListNode);
				}
				linkedListNode = next;
			}
			return list;
		}
	}

	internal static bool WaitDone(int ms)
	{
		lock (gate)
		{
			if (done.Count > 0)
			{
				return true;
			}
			if (queue.Count + running == 0)
			{
				return false;
			}
			Monitor.Wait(gate, ms);
			return done.Count > 0;
		}
	}

	internal static void Shutdown(int waitMs)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		lock (gate)
		{
			stop = true;
			queue.Clear();
			urgent = 0;
			Monitor.PulseAll(gate);
			while (running > 0 && stopwatch.ElapsedMilliseconds < waitMs)
			{
				Monitor.Wait(gate, 20);
			}
		}
	}

	private static void Work()
	{
		while (true)
		{
			DecodeJob value;
			lock (gate)
			{
				while (queue.Count == 0)
				{
					if (stop || (!Monitor.Wait(gate, 10000) && queue.Count == 0))
					{
						threads--;
						return;
					}
				}
				value = queue.First.Value;
				queue.RemoveFirst();
				if (value.Urgent)
				{
					urgent--;
				}
				running++;
			}
			Run(value);
			lock (gate)
			{
				running--;
				done.Enqueue(value);
				Monitor.PulseAll(gate);
			}
		}
	}

	private unsafe static void Run(DecodeJob job)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			if (job.NeedBlank)
			{
				Png.Blank(job.W, job.H);
			}
			if (job.Work != null)
			{
				job.Work(job);
			}
			else if (job.Path != null)
			{
				int len;
				byte[] array = Png.ReadFile(job.Path, out len);
				PngHead pngHead = Png.Parse(array, len);
				if (pngHead.Problem != null)
				{
					job.Problem = pngHead.Problem;
				}
				else if (!pngHead.Supported)
				{
					job.Problem = "необычный PNG";
				}
				else if (pngHead.Width != job.W || pngHead.Height != job.H)
				{
					job.Problem = "размер картинки не тот, что ожидался";
				}
				else
				{
					job.Problem = Png.Decode(array, pngHead, (byte*)(void*)job.Dst, job.DstLen);
				}
			}
		}
		catch (Exception ex)
		{
			job.Problem = ex.Message;
		}
		job.Ms = stopwatch.Elapsed.TotalMilliseconds;
	}
}
