// Line coverage by function, from dotnet-coverage's Cobertura files, with private and public functions apart.
//
//   dotnet dotnet-coverage collect --settings scripts/coverage.settings.xml -f cobertura -o .run/coverage/<p>.cobertura.xml
//       "dotnet tests/RPGGen.<p>.Tests/bin/Debug/net11.0/RPGGen.<p>.Tests.dll --summary"     (one per test project)
//   dotnet fsi scripts/coverage.fsx .run/coverage/*.cobertura.xml [--out <file.md>]
//
// A line counts as covered when any test project ran it, so a private Core function reached only by Engine tests is
// covered. Whether a function is private is read from its `let` line in the source (Cobertura does not say).

open System
open System.IO
open System.Xml.Linq
open System.Text.RegularExpressions

type Method =
    { Project: string
      File: string
      Module: string
      Name: string
      Lines: Map<int, bool> }

type Visibility =
    | Private
    | Public
    | Unknown

let attribute (name: string) (element: XElement) =
    element.Attribute(XName.Get name) |> Option.ofObj |> Option.map _.Value |> Option.defaultValue ""

let elements (name: string) (element: XElement) = element.Elements(XName.Get name) |> List.ofSeq

let methodsOf (path: string) =
    let document = XDocument.Load path

    [ for package in document.Root |> elements "packages" |> List.collect (elements "package") do
          for classElement in package |> elements "classes" |> List.collect (elements "class") do
              let moduleName = attribute "name" classElement
              // Closures and other generated classes carry an @ in their name: their lines belong to the function
              // that holds them, which Cobertura already counts under that function's own lines.
              if not (moduleName.Contains "@") then
                  for methodElement in classElement |> elements "methods" |> List.collect (elements "method") do
                      let lines =
                          methodElement
                          |> elements "lines"
                          |> List.collect (elements "line")
                          |> List.map (fun line -> int (attribute "number" line), int (attribute "hits" line) > 0)
                          |> Map.ofList

                      if not lines.IsEmpty then
                          { Project = attribute "name" package
                            File = attribute "filename" classElement
                            Module = moduleName
                            Name = attribute "name" methodElement
                            Lines = lines } ]

/// One function seen by several test runs: a line is covered when any run covered it.
let merge (methods: Method list) =
    methods
    |> List.groupBy (fun method -> method.File, method.Module, method.Name, Seq.head method.Lines.Keys)
    |> List.map (fun (_, copies) ->
        { copies.Head with
            Lines =
                copies
                |> List.collect (fun copy -> Map.toList copy.Lines)
                |> List.groupBy fst
                |> List.map (fun (line, hits) -> line, hits |> List.exists snd)
                |> Map.ofList })

let sources = Collections.Concurrent.ConcurrentDictionary<string, string array>()

let sourceLines (file: string) =
    sources.GetOrAdd(file, fun path -> if File.Exists path then File.ReadAllLines path else [||])

/// The function's `let` (or `and`/`member`) line: the nearest line above its first covered-or-not line naming it.
let visibility (method: Method) =
    let lines = sourceLines method.File
    let first = Seq.head method.Lines.Keys
    let pattern = Regex($@"^\s*(let|and|member|static member)\b.*\b{Regex.Escape method.Name}\b")

    [ first .. -1 .. max 1 (first - 80) ]
    |> List.tryFind (fun number -> number <= lines.Length && pattern.IsMatch lines[number - 1])
    |> Option.map (fun number ->
        let line = lines[number - 1]

        if Regex.IsMatch(line, @"\b(private|internal)\b") then Private else Public)
    |> Option.defaultValue Unknown

let covered (method: Method) = method.Lines |> Map.filter (fun _ hit -> hit) |> Map.count
let total (method: Method) = method.Lines.Count

let percent part whole =
    if whole = 0 then "-" else $"{100.0 * float part / float whole:F1}%%"

let relative (file: string) =
    let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, ".."))
    Path.GetRelativePath(root, file).Replace('\\', '/')

let report (methods: (Method * Visibility) list) =
    let summary (label: string) (group: (Method * Visibility) list) =
        let functions = group.Length
        let lines = group |> List.sumBy (fst >> total)
        let hit = group |> List.sumBy (fst >> covered)
        let untouched = group |> List.filter (fun (method, _) -> covered method = 0) |> List.length
        $"| {label} | {functions} | {percent hit lines} | {untouched} |"

    let byProject =
        methods
        |> List.groupBy (fun (method, _) -> method.Project)
        |> List.sortBy fst
        |> List.collect (fun (project, group) ->
            [ for visibility in [ Public; Private; Unknown ] do
                  let part = group |> List.filter (fun (_, seen) -> seen = visibility)

                  if not part.IsEmpty then
                      summary $"{project}, {visibility}" part ])

    let gaps (title: string) (keep: Method -> bool) =
        let rows =
            methods
            |> List.filter (fun (method, seen) -> seen = Private && keep method)
            |> List.sortBy (fun (method, _) -> method.File, Seq.head method.Lines.Keys)
            |> List.map (fun (method, _) ->
                $"| `{relative method.File}:{Seq.head method.Lines.Keys}` | `{method.Name}` | {covered method}/{total method} |")

        [ $"## {title} ({rows.Length})"
          ""
          "| Where | Function | Lines covered |"
          "|---|---|---|"
          yield! rows
          "" ]

    [ "# Coverage by function"
      ""
      $"""Generated {DateTime.Now.ToString "yyyy-MM-dd HH:mm"} by `scripts/coverage.fsx`. A line counts when any test project ran it."""
      ""
      "| Project, visibility | Functions | Lines covered | Functions never run |"
      "|---|---|---|---|"
      yield! byProject
      ""
      yield! gaps "Private functions no test runs" (fun method -> covered method = 0)
      yield!
          gaps "Private functions under half covered" (fun method ->
              covered method > 0 && float (covered method) < 0.5 * float (total method)) ]
    |> String.concat "\n"

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail

let rec split (files: string list) (out: string option) (rest: string list) =
    match rest with
    | "--out" :: path :: tail -> split files (Some path) tail
    | file :: tail -> split (file :: files) out tail
    | [] -> List.rev files, out

let files, out = split [] None arguments

if files.IsEmpty then
    eprintfn "usage: dotnet fsi scripts/coverage.fsx <cobertura.xml>... [--out <file.md>]"
    exit 2

let methods =
    files |> List.collect methodsOf |> merge |> List.map (fun method -> method, visibility method)

let text = report methods

match out with
| Some path ->
    File.WriteAllText(path, text)
    printfn $"wrote {path}"
| None -> printfn $"{text}"
