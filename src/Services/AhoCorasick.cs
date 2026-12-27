// ghost.ggCHECKER — Поиск множества подстрок в потоке данных (алгоритм Ахо — Корасик).

using System;
using System.Collections.Generic;

namespace GhostChecker.Services;

/// <summary>
/// Поиск множества подстрок в потоке данных (алгоритм Ахо — Корасик).
/// </summary>
internal sealed class AhoCorasick
{
	private sealed class Node
	{
		public readonly Dictionary<char, Node> Next = new Dictionary<char, Node>();

		public Node Fail;

		public List<int> Out;
	}

	private readonly Node _root = new Node();

	private readonly string[] _patterns;

	public bool IsEmpty => _patterns.Length == 0;

	private AhoCorasick(string[] patterns)
	{
		_patterns = patterns;
	}

	public static AhoCorasick Build(IEnumerable<string> patterns)
	{
		List<string> list = new List<string>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (string pattern in patterns)
		{
			if (!string.IsNullOrEmpty(pattern) && pattern.Length >= 3)
			{
				string item = pattern.ToLowerInvariant();
				if (hashSet.Add(item))
				{
					list.Add(item);
				}
			}
		}
		AhoCorasick ahoCorasick = new AhoCorasick(list.ToArray());
		ahoCorasick.BuildTrie();
		ahoCorasick.BuildFail();
		return ahoCorasick;
	}

	private void BuildTrie()
	{
		for (int i = 0; i < _patterns.Length; i++)
		{
			string obj = _patterns[i];
			Node node = _root;
			string text = obj;
			foreach (char key in text)
			{
				if (!node.Next.TryGetValue(key, out var value))
				{
					value = new Node();
					node.Next[key] = value;
				}
				node = value;
			}
			Node node2 = node;
			if (node2.Out == null)
			{
				node2.Out = new List<int>(1);
			}
			node.Out.Add(i);
		}
	}

	private void BuildFail()
	{
		Queue<Node> queue = new Queue<Node>();
		foreach (KeyValuePair<char, Node> item in _root.Next)
		{
			item.Value.Fail = _root;
			queue.Enqueue(item.Value);
		}
		while (queue.Count > 0)
		{
			Node node = queue.Dequeue();
			foreach (KeyValuePair<char, Node> item2 in node.Next)
			{
				char key = item2.Key;
				Node value = item2.Value;
				Node fail = node.Fail;
				while (fail != null && !fail.Next.ContainsKey(key))
				{
					fail = fail.Fail;
				}
				value.Fail = ((fail != null && fail.Next.TryGetValue(key, out var value2)) ? value2 : _root);
				if (value.Fail.Out != null && value.Fail.Out.Count > 0)
				{
					Node node2 = value;
					if (node2.Out == null)
					{
						node2.Out = new List<int>();
					}
					value.Out.AddRange(value.Fail.Out);
				}
				queue.Enqueue(value);
			}
		}
	}

	public HashSet<string> Search(string text)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		if (string.IsNullOrEmpty(text) || _patterns.Length == 0)
		{
			return hashSet;
		}
		Node node = _root;
		for (int i = 0; i < text.Length; i++)
		{
			char key = char.ToLowerInvariant(text[i]);
			while (node != _root && !node.Next.ContainsKey(key))
			{
				node = node.Fail ?? _root;
			}
			if (node.Next.TryGetValue(key, out var value))
			{
				node = value;
			}
			if (node.Out == null)
			{
				continue;
			}
			foreach (int item in node.Out)
			{
				hashSet.Add(_patterns[item]);
			}
		}
		return hashSet;
	}
}
