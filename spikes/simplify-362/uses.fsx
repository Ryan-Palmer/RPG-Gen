// #362: where each definition of Core and Engine is used, as the compiler sees it. First, for every project P, write
// .run/s362/P.args.json with:
//   dotnet msbuild P.fsproj -t:Rebuild -p:BuildProjectReferences=false -p:ProvideCommandLineArgs=true
//     -p:SkipCompilerExecution=true -p:DesignTimeBuild=true -getItem:FscCommandLineArgs
//   dotnet fsi spikes/simplify-362/uses.fsx > .run/s362/uses.tsv
// One line a definition: file, line, kind, name, private or public, uses in its own file, in other src files, in tests.
// `--opens` prints the `open`s nothing needs instead.
#r "C:/Program Files/dotnet/sdk/11.0.101/FSharp/FSharp.Compiler.Service.dll"

open System
open System.IO
open System.Text.Json
open FSharp.Compiler.CodeAnalysis
open FSharp.Compiler.Symbols

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "../.."))
let checker = FSharpChecker.Create(keepAssemblyContents = false)

let projects =
    [ "src/RPGGen.Core"
      "src/RPGGen.Engine"
      "src/RPGGen.Eval"
      "src/RPGGen.Server"
      "tests/RPGGen.Core.Tests"
      "tests/RPGGen.Engine.Tests"
      "tests/RPGGen.Eval.Tests"
      "tests/RPGGen.Server.Tests" ]

let options (project: string) =
    let folder = Path.Combine(root, project)
    let text = File.ReadAllText(Path.Combine(root, ".run/s362", Path.GetFileName project + ".args.json"))
    use doc = JsonDocument.Parse(text.Substring(text.IndexOf '{'))

    let arguments =
        [| for item in doc.RootElement.GetProperty("Items").GetProperty("FscCommandLineArgs").EnumerateArray() ->
               item.GetProperty("Identity").GetString() |]

    let full (path: string) = Path.GetFullPath(Path.Combine(folder, path))

    let settled =
        arguments
        |> Array.map (fun argument ->
            if argument.StartsWith "-r:" then "-r:" + full (argument.Substring 3)
            elif argument.StartsWith "-" then argument
            else full argument)

    Environment.CurrentDirectory <- folder
    checker.GetProjectOptionsFromCommandLineArgs(Path.Combine(folder, Path.GetFileName project + ".fsproj"), settled)

if fsi.CommandLineArgs |> Array.contains "--opens" then
    for project in projects do
        let given = options project
        let sources, rest = given.OtherOptions |> Array.partition (fun argument -> argument.EndsWith ".fs" && not (argument.StartsWith "-"))
        let options = { given with SourceFiles = Array.append given.SourceFiles sources; OtherOptions = rest }

        for file in options.SourceFiles |> Array.filter (fun file -> not (file.Contains "obj")) do
            let text = File.ReadAllText file
            let _, answer = checker.ParseAndCheckFileInProject(file, 0, FSharp.Compiler.Text.SourceText.ofString text, options) |> Async.RunSynchronously
            match answer with
            | FSharpCheckFileAnswer.Succeeded results ->
                let lines = text.Split '\n'
                for unused in FSharp.Compiler.EditorServices.UnusedOpens.getUnusedOpens (results, (fun line -> lines[line - 1])) |> Async.RunSynchronously do
                    printfn $"{Path.GetRelativePath(root, file)}:{unused.StartLine}: {lines[unused.StartLine - 1].Trim()}"
            | FSharpCheckFileAnswer.Aborted -> eprintfn $"{file}: not checked"
    exit 0

/// Every use: the place of the symbol's declaration, the symbol, and where it is used.
let uses =
    [| for project in projects do
           let results = checker.ParseAndCheckProject(options project) |> Async.RunSynchronously
           eprintfn $"{project}: {results.Diagnostics |> Array.filter _.Severity.IsError |> Array.length} errors"

           for usage in results.GetAllUsesOfAllSymbols() do
               match usage.Symbol.DeclarationLocation with
               | Some place when place.FileName.Contains "RPGGen" -> place, usage
               | _ -> () |]

let keyOf (place: FSharp.Compiler.Text.range) = Path.GetFullPath(place.FileName).ToLowerInvariant(), place.StartLine, place.StartColumn
let short (path: string) = Path.GetRelativePath(root, path).Replace('\\', '/')

for (_, group) in uses |> Array.groupBy (fun (place, _) -> keyOf place) do
    let place, first = group[0]
    let file = short place.FileName

    if file.StartsWith "src/RPGGen.Core" || file.StartsWith "src/RPGGen.Engine" then
        let kind, shown =
            match first.Symbol with
            | :? FSharpMemberOrFunctionOrValue as value when value.IsModuleValueOrMember -> (if value.IsMember then "member" else "let"), not value.Accessibility.IsPrivate
            | :? FSharpField as field -> "field", not field.Accessibility.IsPrivate
            | :? FSharpUnionCase as case -> "case", not case.Accessibility.IsPrivate
            | :? FSharpEntity as entity -> (if entity.IsFSharpModule then "module" else "type"), not entity.Accessibility.IsPrivate
            | :? FSharpActivePatternCase -> "pattern", true
            | _ -> "", true

        if kind <> "" then
            let real = group |> Array.filter (fun (_, usage) -> not usage.IsFromDefinition)
            let from predicate = real |> Array.filter (fun (_, usage) -> predicate (short usage.Range.FileName)) |> Array.length
            let own = from ((=) file)
            let src = from (fun used -> used.StartsWith "src" && used <> file)
            let tests = from _.StartsWith("tests")
            let access = if shown then "public" else "private"
            printfn $"{file}\t{place.StartLine}\t{kind}\t{first.Symbol.DisplayName}\t{access}\t{own}\t{src}\t{tests}"
