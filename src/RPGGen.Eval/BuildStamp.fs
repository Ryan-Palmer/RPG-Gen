/// The commit this binary was built from (#185), for scorecards. An A/B run starts head's binaries
/// (`.run/eval-head-<n>`) from another folder, so the working folder's HEAD would name the wrong build.
/// The SDK stamps the commit into AssemblyInformationalVersion ("1.0.0+<sha>"); RPGGen.Eval.fsproj adds
/// AssemblyMetadata GitDirty=true when the build tree had changes. Never asks git at run time.
module RPGGen.Eval.BuildStamp

open System.Reflection

type Stamp =
    {
        /// The short commit ("b1fd4ab"), "<sha>-dirty" for a build with changes, or "unknown".
        Commit: string
        Dirty: bool
    }

let unknown = "unknown"

let private isHex (text: string) = text <> "" && text |> Seq.forall System.Uri.IsHexDigit

/// The stamp from the informational version and the GitDirty metadata value, as found (None when absent).
let read (informationalVersion: string option) (dirty: string option) =
    let sha =
        informationalVersion
        |> Option.bind (fun version ->
            match version.LastIndexOf '+' with
            | -1 -> None
            | plus -> Some(version.Substring(plus + 1)))
        |> Option.filter isHex
        |> Option.map (fun sha -> sha.Substring(0, min 7 sha.Length))

    let isDirty = sha.IsSome && dirty = Some "true"

    match sha with
    | None -> { Commit = unknown; Dirty = false }
    | Some sha when isDirty ->
        { Commit = $"{sha}-dirty"
          Dirty = true }
    | Some sha -> { Commit = sha; Dirty = false }

/// This binary's stamp (read from the Eval assembly itself, not the entry assembly, which is the test host in tests).
let current =
    let assembly = typeof<Stamp>.Assembly

    let informational =
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        |> Option.ofObj
        |> Option.map _.InformationalVersion

    let dirty =
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        |> Seq.tryFind (fun attribute -> attribute.Key = "GitDirty")
        |> Option.bind (fun attribute -> Option.ofObj attribute.Value)

    read informational dirty
