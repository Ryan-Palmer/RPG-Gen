/// How a page ends (#387, docs/design/page-endings.md): the kinds the Resolver may choose from, and its line in the beat.
module RPGGen.Core.Endings

let all = [ PageEnd.Answer; PageEnd.Find; PageEnd.Outcome; PageEnd.Quiet; PageEnd.Sign ]

/// Pages after a sign that may not end on another: at most one page in three does.
let signRest = 2

/// The kinds on offer for the page after `pages`. None in a fight, on a page the danger's own lines end (#286) and on one
/// that must bring a complication. `before`: the world before the page.
let offered (pages: Page list) (before: World) =
    let codeEnds =
        before.Combat.IsSome
        || (Dangers.live pages before).IsSome
        || before.Notebook.Pending |> List.exists _.IsComplication

    let signLately =
        pages
        |> List.rev
        |> List.truncate signRest
        |> List.exists (fun page -> page.EndsOn = Some PageEnd.Sign)

    if codeEnds then []
    elif signLately then all |> List.except [ PageEnd.Sign ]
    else all

/// The answer with its ending's line as the last of the beat, so whoever reads the beat reads it. An empty line is no
/// ending, and a line the beat has already is not said twice.
let joined (resolution: Resolution) =
    match resolution.Ending |> Option.map (fun ending -> ending, ending.Line.Trim()) with
    | None -> resolution
    | Some(_, "") -> { resolution with Ending = None }
    | Some(ending, line) ->
        { resolution with
            Ending = Some { ending with Line = line }
            Beat = if resolution.Beat.Contains line then resolution.Beat else $"{resolution.Beat.Trim()} {line}".Trim() }

/// The answer with code's own sentence after its beat (a sum paid, #312, #350; a death, #290). That is then what the page
/// must tell last, so the chosen line is no longer the ending; it stays in the beat.
let closedBy (told: string) (resolution: Resolution) =
    { resolution with
        Ending = None
        Beat = $"{resolution.Beat} {told}".Trim() }
