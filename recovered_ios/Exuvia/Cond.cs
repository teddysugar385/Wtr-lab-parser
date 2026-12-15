using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Exuvia;

internal static class Cond
{
	internal static CondNode Parse(JToken token)
	{
		if (token == null)
		{
			return new CondConst(v: true);
		}
		switch (token.Type)
		{
		case JTokenType.Boolean:
			return new CondConst((bool)token);
		case JTokenType.String:
			return new CondNamed
			{
				Name = (string?)token
			};
		case JTokenType.Array:
		{
			CondAll condAll2 = new CondAll();
			{
				foreach (JToken item in (JArray)token)
				{
					condAll2.Items.Add(Parse(item));
				}
				return condAll2;
			}
		}
		case JTokenType.Object:
		{
			CondAll condAll = new CondAll();
			foreach (JProperty item2 in ((JObject)token).Properties())
			{
				condAll.Items.Add(ParseProperty(item2));
			}
			if (condAll.Items.Count != 1)
			{
				return condAll;
			}
			return condAll.Items[0];
		}
		default:
			return new CondUnknown
			{
				What = "условие вида " + token.Type
			};
		}
	}

	private static CondNode ParseProperty(JProperty prop)
	{
		string name = prop.Name;
		JToken value = prop.Value;
		switch (name.ToLowerInvariant())
		{
		case "and":
		case "all":
		{
			CondAll condAll = new CondAll();
			AddItems(condAll.Items, value);
			return condAll;
		}
		case "any":
		case "or":
		{
			CondAny condAny = new CondAny();
			AddItems(condAny.Items, value);
			return condAny;
		}
		case "not":
			return new CondNot
			{
				Inner = Parse(value)
			};
		case "crest":
			return Leaf(CondKind.Crest, value, name);
		case "scene":
			return Leaf(CondKind.Scene, value, name);
		case "scenecontains":
			return Leaf(CondKind.SceneContains, value, name);
		case "packactive":
			return Leaf(CondKind.PackActive, value, name);
		default:
			return new CondUnknown
			{
				What = "условие «" + name + "»"
			};
		}
	}

	private static void AddItems(List<CondNode> list, JToken token)
	{
		if (token is JArray)
		{
			foreach (JToken item in (JArray)token)
			{
				list.Add(Parse(item));
			}
			return;
		}
		list.Add(Parse(token));
	}

	private static CondNode Leaf(CondKind kind, JToken token, string key)
	{
		CondLeaf condLeaf = new CondLeaf
		{
			Kind = kind
		};
		if (token.Type == JTokenType.String)
		{
			condLeaf.Values.Add((string?)token);
		}
		else
		{
			if (!(token is JArray))
			{
				return new CondUnknown
				{
					What = "условие «" + key + "» со сложным значением"
				};
			}
			foreach (JToken item in (JArray)token)
			{
				if (item.Type != JTokenType.String)
				{
					return new CondUnknown
					{
						What = "условие «" + key + "» со сложным значением"
					};
				}
				condLeaf.Values.Add((string?)item);
			}
		}
		return condLeaf;
	}
}
