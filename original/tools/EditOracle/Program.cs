using System.Text.Json;
using System.Xml;
using S1kdTools;
using S1kdTools.Editing;

const string Usage = """
Usage: s1kd-edit-oracle <mode> [arguments]

The original editing library, as a black box. JSON uses the EditJson options of
S1kdTools.Interfaces; models are printed indented.

  project <xml>                         projected EditDocument (JSON)
  projectwith <house.xsl> <xml>         projected with a house stylesheet (JSON)
  raw <xml>                             raw output of the default edit stylesheet
  rawwith <house.xsl> <xml>             raw output of a house stylesheet
  normalize <xml>                       the document as an EditSession serialises it
  apply <xml> <commands.json> [model.json]
                                        apply a command batch; print the XML, optionally write the new model
  palette [<xml>]                       the whole catalogue, or the palette narrowed to <xml> (JSON)
  merge <base> <ours> <theirs>          EditRebase.Merge result
  textmerge <base> <ours> <theirs>      TextMerge.TryMerge result (exit 4 + CONFLICT on conflict)
  diff <a> <b>                          TextMerge.Diff hunks, one JSON object per line
  revision <file> | revstr <string>     EditRevision.Of
  describe <commands.json>              EditSession.Label for a batch
  session <xml> <op>...                 scripted session: apply:<json> | undo | redo | setxml:<file>
  xpathof <xml> <xpath>                 XmlUtils.XPathOf of every node the XPath selects
  glue                                  the provider found by S1kdToolsRuntime

Errors: the exception type and message on stderr, exit 3.
""";
var a = args;
if (a.Length == 0 || a[0] is "-h" or "--help") { Console.Write(Usage); return; }
var opts = EditJson.Options;
var pretty = new JsonSerializerOptions(opts) { WriteIndented = true };
string J(object o) => JsonSerializer.Serialize(o, pretty);
try
{
switch (a[0])
{
    case "project": {
        var s = EditSession.Parse(File.ReadAllText(a[1]));
        Console.WriteLine(J(s.Model)); break; }
    case "projectwith": {
        var prof = new EditProfile(EditStylesheet.FromFile(a[1]));
        var s2 = EditSession.Parse(File.ReadAllText(a[2]), prof);
        Console.WriteLine(J(s2.Model)); break; }
    case "rawwith": {
        var prof = new EditProfile(EditStylesheet.FromFile(a[1]));
        Console.Write(EditProjection.Transform(XmlUtils.ReadMem(File.ReadAllText(a[2])), prof).OuterXml); break; }
    case "raw": {
        var d = XmlUtils.ReadMem(File.ReadAllText(a[1]));
        var o = EditProjection.Transform(d);
        Console.Write(o.OuterXml); break; }
    case "normalize": {
        Console.Write(EditSession.Parse(File.ReadAllText(a[1])).Xml); break; }
    case "apply": {
        var s = EditSession.Parse(File.ReadAllText(a[1]));
        var cmds = JsonSerializer.Deserialize<List<EditCommand>>(File.ReadAllText(a[2]), opts)!;
        s.Apply(cmds);
        Console.Write(s.Xml);
        if (a.Length > 3) File.WriteAllText(a[3], J(s.Model));
        break; }
    case "palette": {
        if (a.Length > 1) Console.WriteLine(J(EditPalette.Build(EditSession.Parse(File.ReadAllText(a[1])).Model)));
        else Console.WriteLine(J(EditPalette.Build()));
        break; }
    case "merge": {
        Console.Write(EditRebase.Merge(File.ReadAllText(a[1]), File.ReadAllText(a[2]), File.ReadAllText(a[3]))); break; }
    case "textmerge": {
        var ok = TextMerge.TryMerge(File.ReadAllText(a[1]), File.ReadAllText(a[2]), File.ReadAllText(a[3]), out var mm);
        if (ok) Console.Write(mm); else { Console.Error.WriteLine("CONFLICT"); Environment.Exit(4); } break; }
    case "diff": {
        foreach (var h in TextMerge.Diff(File.ReadAllText(a[1]), File.ReadAllText(a[2]))) Console.WriteLine(JsonSerializer.Serialize(h)); break; }
    case "revision": Console.WriteLine(EditRevision.Of(File.ReadAllText(a[1]))); break;
    case "revstr": Console.WriteLine(EditRevision.Of(a[1])); break;
    case "describe": {
        var cmds = JsonSerializer.Deserialize<List<EditCommand>>(File.ReadAllText(a[1]), opts)!;
        Console.WriteLine(EditSession.Label(cmds)); break; }
    case "session": {
        // scripted: file, then ops: apply:<json>|undo|redo|setxml:<file>|state
        var s = EditSession.Parse(File.ReadAllText(a[1]));
        for (int i = 2; i < a.Length; i++) {
            var op = a[i];
            try {
            if (op.StartsWith("apply:")) { var c = JsonSerializer.Deserialize<List<EditCommand>>(File.ReadAllText(op[6..]), opts)!; s.Apply(c); }
            else if (op == "undo") Console.WriteLine("undo -> " + s.Undo());
            else if (op == "redo") Console.WriteLine("redo -> " + s.Redo());
            else if (op.StartsWith("setxml:")) s.SetXml(File.ReadAllText(op[7..]));
            } catch (Exception e) { Console.WriteLine($"{op} !! {e.GetType().Name}: {e.Message}"); }
            Console.WriteLine($"{op}: undo={s.UndoDepth}/{s.UndoLabel ?? "null"} redo={s.RedoDepth}/{s.RedoLabel ?? "null"} rev={EditRevision.Of(s.Xml)}");
        }
        break; }
    case "glue": {
        var t = S1kdToolsRuntime.TryCreate(typeof(EditProfile).Assembly)!;
        Console.WriteLine(t.GetType().FullName + " " + t.Version);
        break; }
    default: Console.Error.Write(Usage); Environment.Exit(2); break;
    case "xpathof": {
        var d = XmlUtils.ReadMem(File.ReadAllText(a[1]));
        foreach (XmlNode n in d.SelectNodes(a[2])!) Console.WriteLine(XmlUtils.XPathOf(n));
        break; }
}
}
catch (Exception e) { Console.Error.WriteLine($"{e.GetType().FullName}: {e.Message}"); Environment.Exit(3); }
