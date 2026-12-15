using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal sealed class FieldInfo
{
	public string Name;
	public string Type;
	public bool IsStatic;
}

internal sealed class PropInfo
{
	public string Name;
	public string Type;
	public bool HasGet;
	public bool HasSet;
	public int GetterParams;
	public int SetterParams;
	public bool StaticGet;
	public bool StaticSet;
}

internal sealed class TypeEntry
{
	public string Assembly = "";
	public string Namespace = "";
	public string Name = "";
	public int GenericArity;
	public TypeEntry Parent;
	public readonly List<TypeEntry> Nested = new List<TypeEntry>();
	public string Kind = "class";
	public string BaseType = "";
	public readonly List<FieldInfo> Fields = new List<FieldInfo>();
	public readonly SortedSet<string> Methods = new SortedSet<string>(StringComparer.Ordinal);
	public readonly SortedSet<string> Ctors = new SortedSet<string>(StringComparer.Ordinal);
	public readonly SortedSet<string> Props = new SortedSet<string>(StringComparer.Ordinal);
	public readonly Dictionary<string, PropInfo> PropMap = new Dictionary<string, PropInfo>(StringComparer.Ordinal);
	public readonly List<string> Extra = new List<string>();

	public string FullPath
	{
		get
		{
			if (Parent != null)
			{
				return Parent.FullPath + "/" + Name;
			}
			return Namespace.Length > 0 ? Namespace + "." + Name : Name;
		}
	}

	public string CSharpPath
	{
		get
		{
			if (Parent != null)
			{
				return Parent.CSharpPath + "." + Name;
			}
			return Namespace.Length > 0 ? "global::" + Namespace + "." + Name : "global::" + Name;
		}
	}
}

internal static class Program
{
	private static readonly HashSet<string> SkipPrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"System", "mscorlib", "netstandard", "Mono", "UnityEngine", "Unity.", "BepInEx", "0Harmony", "Newtonsoft",
		"JetBrains", "Microsoft", "Accessibility", "Facades"
	};

	private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.Ordinal)
	{
		"abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
		"continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
		"false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
		"internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
		"params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
		"sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
		"uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while"
	};

	private static readonly Dictionary<string, string> BaseOverrides = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "UnityEngine.UI.MenuSelectable", "UnityEngine.UI.Selectable" },
		{ "UnityEngine.UI.MenuButton", "UnityEngine.UI.MenuSelectable" },
		{ "UnityEngine.UI.PauseMenuButton", "UnityEngine.UI.MenuSelectable" }
	};

	private static readonly HashSet<string> EnumOverrides = new HashSet<string>(StringComparer.Ordinal)
	{
		"TeamCherry.Localization.LanguageCode",
		"GlobalEnums.UIState",
		"GlobalEnums.MainMenuState"
	};

	// typeFullPath::MethodName/paramCount -> parameter names (used when the mod source passes named arguments)
	private static readonly Dictionary<string, string[]> ParamNameOverrides = new Dictionary<string, string[]>(StringComparer.Ordinal)
	{
	};

	private static readonly Dictionary<string, TypeEntry> Entries = new Dictionary<string, TypeEntry>(StringComparer.Ordinal);
	private static readonly Dictionary<string, bool> FieldStatic = new Dictionary<string, bool>(StringComparer.Ordinal);
	private static readonly Dictionary<string, HashSet<string>> Deps = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
	private static ModuleDefinition Module;

	public static int Main(string[] args)
	{
		if (args.Length >= 2 && args[0] == "--refs")
		{
			ModuleDefinition built = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { ReadSymbols = false, InMemory = true }).MainModule;
			Console.WriteLine("== built assembly references ==");
			foreach (AssemblyNameReference ar in built.AssemblyReferences)
			{
				Console.WriteLine(ar.Name + " v" + ar.Version);
			}
			return 0;
		}
		if (args.Length < 3)
		{
			Console.Error.WriteLine("usage: StubGen <original Exuvia.dll> <stub output dir> <GameStubs.props>");
			return 2;
		}
		string input = args[0];
		string stubsDir = args[1];
		string propsPath = args[2];
		Module = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { ReadSymbols = false, InMemory = true }).MainModule;
		foreach (AssemblyNameReference ar in Module.AssemblyReferences)
		{
			Console.WriteLine("[StubGen] ref " + ar.Name + " v" + ar.Version);
		}

		ScanFieldUsage();
		foreach (TypeReference tr in Module.GetTypeReferences())
		{
			TryAddType(tr);
		}
		foreach (MemberReference member in Module.GetMemberReferences())
		{
			AddMember(member);
		}

		Classify();
		Emit(stubsDir, propsPath);
		return 0;
	}

	private static void ScanFieldUsage()
	{
		foreach (TypeDefinition type in Module.GetTypes())
		{
			foreach (MethodDefinition method in type.Methods)
			{
				if (!method.HasBody)
				{
					continue;
				}
				foreach (Instruction instr in method.Body.Instructions)
				{
					if (!(instr.Operand is FieldReference fr) || fr.DeclaringType == null)
					{
						continue;
					}
					string asm = AssemblyOf(fr.DeclaringType);
					if (asm == null || !IsTargetAssembly(asm))
					{
						continue;
					}
					string key = TypeFullPathOf(fr.DeclaringType) + "::" + fr.Name;
					string op = instr.OpCode.Name ?? "";
					if (op.StartsWith("ldsfld") || op.StartsWith("stsfld"))
					{
						FieldStatic[key] = true;
					}
					else if (op.StartsWith("ldfld") || op.StartsWith("stfld"))
					{
						FieldStatic[key] = false;
					}
				}
			}
		}
	}

	private static bool IsTargetAssembly(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return false;
		}
		foreach (string p in SkipPrefixes)
		{
			if (name.Equals(p, StringComparison.OrdinalIgnoreCase) || name.StartsWith(p + ".", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		if (name.StartsWith("System", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Unity", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return true;
	}

	private static TypeReference Unwrap(TypeReference tr)
	{
		while (tr is TypeSpecification spec && !(tr is GenericInstanceType))
		{
			tr = spec.ElementType;
		}
		if (tr is GenericInstanceType git)
		{
			return git.ElementType;
		}
		return tr;
	}

	private static string AssemblyOf(TypeReference tr)
	{
		TypeReference t = tr;
		while (t.DeclaringType != null)
		{
			t = t.DeclaringType;
		}
		IMetadataScope scope = t.Scope;
		if (scope is AssemblyNameReference anr)
		{
			return anr.Name;
		}
		if (scope is ModuleDefinition)
		{
			return null;
		}
		TypeReference walk = tr;
		while (walk != null)
		{
			if (walk.Scope is AssemblyNameReference a)
			{
				return a.Name;
			}
			walk = walk.DeclaringType;
		}
		return null;
	}

	private static string CleanName(string name)
	{
		if (name == null)
		{
			return "X";
		}
		int tick = name.IndexOf('`');
		if (tick > 0)
		{
			name = name.Substring(0, tick);
		}
		return name;
	}

	private static string Escape(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "_";
		}
		if (Keywords.Contains(name))
		{
			return "@" + name;
		}
		return name;
	}

	private static string TypeFullPathOf(TypeReference tr)
	{
		TypeReference t = Unwrap(tr);
		var names = new List<string>();
		TypeReference cur = t;
		string ns = "";
		while (cur != null)
		{
			names.Add(CleanName(cur.Name));
			ns = cur.Namespace ?? "";
			cur = cur.DeclaringType;
		}
		names.Reverse();
		string path = string.Join("/", names);
		return ns.Length > 0 ? ns + "." + path : path;
	}

	private static TypeEntry TryAddType(TypeReference tr)
	{
		if (tr == null)
		{
			return null;
		}
		tr = Unwrap(tr);
		string asm = AssemblyOf(tr);
		if (asm == null || !IsTargetAssembly(asm))
		{
			return null;
		}
		string full = TypeFullPathOf(tr);
		string key = asm + "|" + full;
		if (Entries.TryGetValue(key, out TypeEntry existing))
		{
			return existing;
		}
		TypeEntry parent = null;
		if (tr.DeclaringType != null)
		{
			parent = TryAddType(tr.DeclaringType);
		}
		TypeEntry entry = new TypeEntry();
		entry.Assembly = asm;
		entry.Namespace = tr.Namespace ?? "";
		entry.Name = CleanName(tr.Name);
		entry.Parent = parent;
		entry.GenericArity = tr.GenericParameters != null ? tr.GenericParameters.Count : 0;
		if (parent != null)
		{
			parent.Nested.Add(entry);
		}
		Entries[key] = entry;
		if (!Deps.ContainsKey(asm))
		{
			Deps[asm] = new HashSet<string>(StringComparer.Ordinal);
		}
		return entry;
	}

	private static void NoteType(TypeReference tr, string fromAsm)
	{
		if (tr == null)
		{
			return;
		}
		if (tr is ArrayType at)
		{
			NoteType(at.ElementType, fromAsm);
			return;
		}
		if (tr is ByReferenceType br)
		{
			NoteType(br.ElementType, fromAsm);
			return;
		}
		if (tr is PointerType pt)
		{
			NoteType(pt.ElementType, fromAsm);
			return;
		}
		if (tr is GenericInstanceType git)
		{
			NoteType(git.ElementType, fromAsm);
			foreach (TypeReference arg in git.GenericArguments)
			{
				NoteType(arg, fromAsm);
			}
			return;
		}
		if (tr is TypeSpecification spec)
		{
			NoteType(spec.ElementType, fromAsm);
			return;
		}
		if (tr is GenericParameter)
		{
			return;
		}
		string asm = AssemblyOf(tr);
		if (asm != null && asm != fromAsm && IsTargetAssembly(asm))
		{
			Deps[fromAsm].Add(asm);
		}
		TryAddType(tr);
	}

	private static void AddMember(MemberReference member)
	{
		if (member == null || member.DeclaringType == null)
		{
			return;
		}
		TypeReference dt = Unwrap(member.DeclaringType);
		TypeEntry entry = TryAddType(dt);
		if (entry == null)
		{
			return;
		}
		if (member is MethodReference mr)
		{
			if (mr is GenericInstanceMethod gim)
			{
				mr = gim.ElementMethod;
			}
			string name = mr.Name;
			if (name == ".cctor")
			{
				return;
			}
			NoteType(mr.ReturnType, entry.Assembly);
			foreach (ParameterDefinition p in mr.Parameters)
			{
				NoteType(p.ParameterType, entry.Assembly);
			}
			string pars = Params(mr);
			if (name == ".ctor")
			{
				entry.Ctors.Add("public " + entry.Name + "(" + pars + ") { }");
				return;
			}
			if (name.StartsWith("get_") || name.StartsWith("set_"))
			{
				bool isGet = name.StartsWith("get_");
				string pname = name.Substring(4);
				if (pname.Length == 0)
				{
					return;
				}
				if (!entry.PropMap.TryGetValue(pname, out PropInfo pi))
				{
					pi = new PropInfo();
					pi.Name = pname;
					entry.PropMap[pname] = pi;
				}
				bool isStatic = !mr.HasThis;
				if (isGet)
				{
					pi.HasGet = true;
					pi.Type = Cs(mr.ReturnType);
					pi.GetterParams = mr.Parameters.Count;
					pi.StaticGet = isStatic;
				}
				else
				{
					pi.HasSet = true;
					pi.SetterParams = mr.Parameters.Count;
					pi.StaticSet = isStatic;
					if (pi.Type == null && mr.Parameters.Count >= 1)
					{
						pi.Type = Cs(mr.Parameters[0].ParameterType);
					}
				}
				return;
			}
			if (name.StartsWith("add_") || name.StartsWith("remove_"))
			{
				return;
			}
			bool methodStatic = !mr.HasThis;
			string gen = mr.GenericParameters.Count > 0 ? "<" + string.Join(", ", Enumerable.Range(0, mr.GenericParameters.Count).Select(i => "TM" + i)) + ">" : "";
			string sig = "public " + (methodStatic ? "static " : "") + Cs(mr.ReturnType) + " " + Escape(name) + gen + "(" + pars + ") { throw new global::System.NotImplementedException(); }";
			entry.Methods.Add(sig);
		}
		else if (member is FieldReference fr)
		{
			NoteType(fr.FieldType, entry.Assembly);
			string key = entry.FullPath + "::" + fr.Name;
			bool isStatic = FieldStatic.TryGetValue(key, out bool st) && st;
			FieldInfo fi = new FieldInfo();
			fi.Name = fr.Name;
			fi.Type = Cs(fr.FieldType);
			fi.IsStatic = isStatic;
			entry.Fields.Add(fi);
		}
	}

	private static string Params(MethodReference mr)
	{
		var parts = new List<string>();
		string key = mr.DeclaringType != null ? TypeFullPathOf(mr.DeclaringType) + "::" + mr.Name + "/" + mr.Parameters.Count : "";
		ParamNameOverrides.TryGetValue(key, out string[] names);
		for (int i = 0; i < mr.Parameters.Count; i++)
		{
			ParameterDefinition p = mr.Parameters[i];
			TypeReference pt = p.ParameterType;
			bool byRef = pt is ByReferenceType;
			TypeReference core = byRef ? ((ByReferenceType)pt).ElementType : pt;
			string s = "";
			if (byRef)
			{
				s += "ref ";
			}
			bool isLast = i == mr.Parameters.Count - 1;
			if (isLast && !byRef && core is ArrayType arr && arr.Rank == 1)
			{
				s += "params ";
			}
			string pname = names != null && i < names.Length && !string.IsNullOrEmpty(names[i]) ? names[i] : "p" + i;
			s += Cs(core) + " " + Escape(pname);
			parts.Add(s);
		}
		return string.Join(", ", parts);
	}

	private static string Cs(TypeReference t)
	{
		if (t == null)
		{
			return "object";
		}
		if (t is ByReferenceType br)
		{
			return Cs(br.ElementType);
		}
		if (t is PointerType pt)
		{
			return Cs(pt.ElementType) + "*";
		}
		if (t is ArrayType at)
		{
			return Cs(at.ElementType) + "[" + new string(',', at.Rank - 1) + "]";
		}
		if (t is GenericInstanceType git)
		{
			var sb = new StringBuilder(Cs(git.ElementType));
			sb.Append('<');
			for (int i = 0; i < git.GenericArguments.Count; i++)
			{
				if (i > 0)
				{
					sb.Append(", ");
				}
				sb.Append(Cs(git.GenericArguments[i]));
			}
			sb.Append('>');
			return sb.ToString();
		}
		if (t is GenericParameter gp)
		{
			return (gp.Type == GenericParameterType.Method ? "TM" : "TT") + gp.Position;
		}
		if (t is TypeSpecification spec)
		{
			return Cs(spec.ElementType);
		}
		string name = CleanName(t.Name);
		string ns = t.Namespace ?? "";
		if (name == "Void" && (ns.Length == 0 || ns == "System"))
		{
			return "void";
		}
		if (t.DeclaringType != null)
		{
			return Cs(t.DeclaringType) + "." + Escape(name);
		}
		string full = ns.Length > 0 ? ns + "." + name : name;
		return "global::" + string.Join(".", full.Split('.').Select(Escape));
	}

	private static void Classify()
	{
		foreach (TypeEntry e in Entries.Values)
		{
			if (Deps.TryGetValue(e.Assembly, out HashSet<string> d))
			{
				d.Remove(e.Assembly);
			}
			if (e.Kind == "enum")
			{
				continue;
			}
			bool onlyFields = e.Methods.Count == 0 && e.Ctors.Count == 0 && e.PropMap.Count == 0 && e.Fields.Count > 0;
			bool allStatic = e.Fields.Count > 0 && e.Fields.All(f => f.IsStatic);
			if (EnumOverrides.Contains(e.FullPath) || e.Namespace == "GlobalEnums" || (onlyFields && allStatic) || e.Name.EndsWith("ButtonType", StringComparison.Ordinal) || e.Name == "LanguageCode" || e.Name == "FlipMode")
			{
				e.Kind = "enum";
				continue;
			}
			e.Kind = "class";
			if (BaseOverrides.TryGetValue(e.FullPath, out string b))
			{
				e.BaseType = b;
			}
			else
			{
				e.BaseType = "UnityEngine.MonoBehaviour";
			}
		}
	}

	private static string BaseCs(TypeEntry e)
	{
		string b = e.BaseType;
		if (string.IsNullOrEmpty(b))
		{
			return "global::UnityEngine.MonoBehaviour";
		}
		if (b == "UnityEngine.Selectable" || b == "UnityEngine.UI.Selectable" || b == "UnityEngine.UI.MenuSelectable")
		{
			return "global::" + b;
		}
		if (b.StartsWith("UnityEngine", StringComparison.Ordinal))
		{
			return "global::" + b;
		}
		// another generated stub type: find it
		foreach (TypeEntry other in Entries.Values)
		{
			if (other.FullPath == b && other != e)
			{
				return other.CSharpPath;
			}
		}
		return "global::UnityEngine.MonoBehaviour";
	}

	private static void Emit(string stubsDir, string propsPath)
	{
		Directory.CreateDirectory(stubsDir);
		var byAsm = Entries.Values.GroupBy(e => e.Assembly).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
		var props = new StringBuilder();
		props.AppendLine("<Project>");
		props.AppendLine("  <ItemGroup>");
		string propsDir = Path.GetDirectoryName(Path.GetFullPath(propsPath));
		foreach (IGrouping<string, TypeEntry> g in byAsm)
		{
			string asm = g.Key;
			string dir = Path.Combine(stubsDir, asm);
			Directory.CreateDirectory(dir);
			string csPath = Path.Combine(dir, "Stubs.cs");
			var sb = new StringBuilder();
			sb.AppendLine("// <auto-generated> compile-time stubs generated by tools/StubGen from the original Exuvia 1.1.3 metadata </auto-generated>");
			sb.AppendLine("#pragma warning disable");
			var top = g.Where(e => e.Parent == null).OrderBy(e => e.FullPath, StringComparer.Ordinal).ToList();
			var byNs = top.GroupBy(e => e.Namespace).OrderBy(x => x.Key, StringComparer.Ordinal);
			foreach (var nsGroup in byNs)
			{
				int indent = 0;
				if (nsGroup.Key.Length > 0)
				{
					sb.AppendLine("namespace " + nsGroup.Key);
					sb.AppendLine("{");
					indent = 1;
				}
				foreach (TypeEntry e in nsGroup)
				{
					EmitType(sb, e, indent);
				}
				if (nsGroup.Key.Length > 0)
				{
					sb.AppendLine("}");
				}
			}
			File.WriteAllText(csPath, sb.ToString());
			string projPath = Path.Combine(dir, asm + ".csproj");
			var proj = new StringBuilder();
			proj.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
			proj.AppendLine("  <PropertyGroup>");
			proj.AppendLine("    <TargetFramework>netstandard2.1</TargetFramework>");
			proj.AppendLine("    <AssemblyName>" + XmlEscape(asm) + "</AssemblyName>");
			proj.AppendLine("    <RootNamespace></RootNamespace>");
			proj.AppendLine("    <LangVersion>11.0</LangVersion>");
			proj.AppendLine("    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>");
			proj.AppendLine("    <AssemblyVersion>0.0.0.0</AssemblyVersion>");
			proj.AppendLine("    <FileVersion>0.0.0.0</FileVersion>");
			proj.AppendLine("    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>");
			proj.AppendLine("    <Nullable>disable</Nullable>");
			proj.AppendLine("    <NoWarn>CS0108;CS0109;CS0114;CS0169;CS0414;CS0649;CS0067;CS0618;CS8632;CS0824;CS0626;CS0660;CS0661</NoWarn>");
			proj.AppendLine("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>");
			proj.AppendLine("  </PropertyGroup>");
			proj.AppendLine("  <ItemGroup>");
			proj.AppendLine("    <Compile Include=\"Stubs.cs\" />");
			proj.AppendLine("  </ItemGroup>");
			if (Deps.TryGetValue(asm, out HashSet<string> deps) && deps.Count > 0)
			{
				proj.AppendLine("  <ItemGroup>");
				foreach (string dep in deps.OrderBy(x => x, StringComparer.Ordinal))
				{
					string depProj = Path.Combine(stubsDir, dep, dep + ".csproj");
					if (File.Exists(depProj) || byAsm.Any(x => x.Key == dep))
					{
						string rel = Path.GetRelativePath(dir, depProj).Replace('\\', '/');
						proj.AppendLine("    <ProjectReference Include=\"" + XmlEscape(rel) + "\" />");
					}
				}
				proj.AppendLine("  </ItemGroup>");
			}
			proj.AppendLine("</Project>");
			File.WriteAllText(projPath, proj.ToString());
			string relToProps = Path.GetRelativePath(propsDir, projPath).Replace('\\', '/');
			props.AppendLine("    <ProjectReference Include=\"" + XmlEscape(relToProps) + "\" />");
			int types = g.Count();
			int enums = g.Count(x => x.Kind == "enum");
			Console.WriteLine("[StubGen] " + asm + ": " + types + " types (" + enums + " enums), deps: " + string.Join(",", Deps.TryGetValue(asm, out HashSet<string> dd) ? dd : new HashSet<string>()));
			foreach (TypeEntry e in g.OrderBy(x => x.FullPath, StringComparer.Ordinal))
			{
				Console.WriteLine("  " + e.Kind + " " + e.FullPath + " : " + BaseCs(e) + "  fields=" + e.Fields.Count + " methods=" + e.Methods.Count + " props=" + e.PropMap.Count);
			}
		}
		props.AppendLine("  </ItemGroup>");
		props.AppendLine("</Project>");
		File.WriteAllText(propsPath, props.ToString());
	}

	private static void EmitType(StringBuilder sb, TypeEntry e, int indent)
	{
		string pad = new string('\t', indent);
		if (e.Kind == "enum")
		{
			var names = e.Fields.Select(f => Escape(f.Name)).Distinct().ToList();
			if (names.Count == 0)
			{
				names.Add("None");
			}
			sb.AppendLine(pad + "public enum " + e.Name);
			sb.AppendLine(pad + "{");
			for (int i = 0; i < names.Count; i++)
			{
				sb.AppendLine(pad + "\t" + names[i] + " = " + i + (i < names.Count - 1 ? "," : ""));
			}
			sb.AppendLine(pad + "}");
			return;
		}
		string gen = e.GenericArity > 0 ? "<" + string.Join(", ", Enumerable.Range(0, e.GenericArity).Select(i => "TT" + i)) + ">" : "";
		string baseClause = e.Kind == "struct" ? "" : " : " + BaseCs(e);
		sb.AppendLine(pad + "public " + e.Kind + " " + e.Name + gen + baseClause);
		sb.AppendLine(pad + "{");
		string inner = pad + "\t";
		foreach (TypeEntry nested in e.Nested.OrderBy(x => x.FullPath, StringComparer.Ordinal))
		{
			EmitType(sb, nested, indent + 1);
		}
		foreach (FieldInfo f in e.Fields)
		{
			sb.AppendLine(inner + "public " + (f.IsStatic ? "static " : "") + f.Type + " " + Escape(f.Name) + ";");
		}
		foreach (PropInfo pi in e.PropMap.Values.OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			if (pi.GetterParams > 0 || pi.SetterParams > 1)
			{
				continue;
			}
			string acc = "";
			if (pi.HasGet)
			{
				acc += " get { throw new global::System.NotImplementedException(); }";
			}
			if (pi.HasSet)
			{
				acc += " set { }";
			}
			if (acc.Length == 0)
			{
				continue;
			}
			string st = (pi.HasGet ? pi.StaticGet : pi.StaticSet) ? "static " : "";
			sb.AppendLine(inner + "public " + st + (pi.Type ?? "object") + " " + Escape(pi.Name) + " {" + acc + " }");
		}
		foreach (string c in e.Ctors)
		{
			sb.AppendLine(inner + c);
		}
		foreach (string m in e.Methods)
		{
			sb.AppendLine(inner + m);
		}
		foreach (string x in e.Extra)
		{
			sb.AppendLine(inner + x);
		}
		sb.AppendLine(pad + "}");
	}

	private static string XmlEscape(string s)
	{
		return s.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
	}
}
