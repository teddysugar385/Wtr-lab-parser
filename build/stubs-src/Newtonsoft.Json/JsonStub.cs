using System;
using System.Collections;
using System.Collections.Generic;

namespace Newtonsoft.Json.Linq
{
	public enum JTokenType
	{
		None = 0,
		Object = 1,
		Array = 2,
		Constructor = 3,
		Property = 4,
		Comment = 5,
		Integer = 6,
		Float = 7,
		String = 8,
		Boolean = 9,
		Null = 10,
		Undefined = 11,
		Date = 12,
		Raw = 13,
		Bytes = 14,
		Guid = 15,
		Uri = 16,
		TimeSpan = 17
	}

	public abstract class JToken : IEnumerable<JToken>
	{
		public JTokenType Type
		{
			get { return JTokenType.None; }
		}

		public static explicit operator string(JToken value)
		{
			return null;
		}

		public static explicit operator bool(JToken value)
		{
			return false;
		}

		public IEnumerator<JToken> GetEnumerator()
		{
			return null;
		}

		IEnumerator IEnumerable.GetEnumerator()
		{
			return null;
		}
	}

	public class JObject : JToken
	{
		public JToken this[string propertyName]
		{
			get { return null; }
		}

		public static JObject Parse(string json)
		{
			return null;
		}

		public IEnumerable<JProperty> Properties()
		{
			return null;
		}
	}

	public class JArray : JToken
	{
		public JArray()
		{
		}
	}

	public class JProperty : JToken
	{
		public string Name
		{
			get { return null; }
		}

		public JToken Value
		{
			get { return null; }
		}
	}
}
