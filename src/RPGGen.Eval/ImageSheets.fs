/// Contact sheets for drawn stories (docs/evals.md § 3): one page per scenario with its portraits, every page
/// picture, the prompt, seed and timings, the cast, each character's checklist and the judge's answers. Pure HTML
/// from values; Images.fs reads and writes the files.
module RPGGen.Eval.ImageSheets

open System
open System.Net
open RPGGen.Core
open RPGGen.Engine

/// One line of drawn.jsonl: a page picture made by `images draw`.
type Drawn =
    {
        Scenario: string
        Story: string
        Page: int
        /// Relative to the story folder; None when the picture failed.
        Image: string option
        Prompt: string
        Seed: uint64
        Cast: string list
        /// Portraits made for this page (the others were on disk).
        Portraits: string list
        Timings: Map<string, float>
        GpuBefore: int
        GpuAfter: int option
        /// Why the CPU read the words of one of the pictures (#34).
        WordsOnCpu: string option
        Error: string option
    }

/// What a sheet shows for one story.
type StorySheet =
    {
        Scenario: string
        Story: string
        /// From the sheet's folder to the story folder, with a trailing slash ("../stories/compass-shore/").
        Prefix: string
        Pages: Page list
        /// The story header's art style preset (#10), for a prompt recomputed without drawn.jsonl.
        Style: string option
        Drawn: Map<int, Drawn>
        /// The judge's answer per question (majority over repeats); empty when not judged.
        Answers: (Vision.Question * Vision.Answer) list
        /// Questions whose verdict differed between repeats.
        Flipped: Set<Vision.Key>
        HasImage: string -> bool
        /// Whether the set asks controls (every set but the planted faults, #236).
        Design: Vision.ControlDesign
    }

let private encode (text: string) = WebUtility.HtmlEncode text

let private mark (flipped: Set<Vision.Key>) (question: Vision.Question, answer: Vision.Answer) =
    let unstable = if flipped.Contains(Vision.keyOf question) then " ≠" else ""

    match answer.P with
    | Some p when p >= 0.5 -> $"<span class=yes>✓ {p:F2}{unstable}</span>"
    | Some p -> $"<span class=no>✗ {p:F2}{unstable}</span>"
    | None -> $"<span class=none>? unanswered{unstable}</span>"

let private find (sheet: StorySheet) (where: Vision.Question -> bool) = sheet.Answers |> List.filter (fst >> where)

let private attributeList (sheet: StorySheet) (character: Character) (where: Vision.Question -> bool) =
    let answers = find sheet (fun question -> where question && question.Kind = Vision.Shown)

    Checklist.attributes (Illustrate.looks character)
    |> List.map (fun attribute ->
        let verdict =
            answers
            |> List.tryFind (fun (question, _) -> question.Attribute = Some attribute)
            |> Option.map (mark sheet.Flipped)
            |> Option.defaultValue ""

        $"<li>{encode attribute} {verdict}</li>")
    |> String.concat ""

let private portraitFigure (sheet: StorySheet) (character: Character) =
    let image = Illustrate.portraitPath character.Id
    let id = Id.character character.Id

    let picture =
        if sheet.HasImage image then
            $"<img src='{encode (sheet.Prefix + image)}' width=192>"
        else
            "<div class=missing>no portrait</div>"

    let ownPortrait (question: Vision.Question) =
        question.Image = image && question.Character = Some id && not question.Control

    let control =
        find sheet (fun question -> question.Image = image && question.Control && question.Kind = Vision.Present)
        |> List.map (fun (question, answer) ->
            let name = question.Name |> Option.defaultValue "?"
            $"<div class=control>control: is {encode name} here? {mark sheet.Flipped (question, answer)}</div>")
        |> String.concat ""

    $"<figure class=portrait>{picture}<figcaption><b>{encode character.Name}</b> ({encode id})<br><i>{encode (Illustrate.looks character)}</i><ul>{attributeList sheet character ownPortrait}</ul>{control}</figcaption></figure>"

let private pageFigure (sheet: StorySheet) (page: Page) =
    let image = Illustrate.pagePath page.Number
    let world = Illustrate.worldAt sheet.Pages page.Number
    let shot = Illustrate.shotOf page world

    let cast =
        match sheet.Drawn.TryFind page.Number with
        | Some drawn -> drawn.Cast |> List.choose (fun id -> World.tryCharacter (CharacterId id) world)
        | None -> Vision.castOf sheet.Pages page.Number

    let prompt, seed, timings, note =
        match sheet.Drawn.TryFind page.Number with
        | Some drawn ->
            let timings =
                drawn.Timings
                |> Map.toList
                |> List.map (fun (stage, seconds) -> $"{stage} {seconds:F1} s")
                |> String.concat ", "

            let gpu =
                match drawn.GpuAfter with
                | Some after -> $"; GPU MiB {drawn.GpuBefore} before, {after} after"
                | None -> ""

            let error =
                drawn.Error
                |> Option.map (fun error -> $"<div class=no>failed: {encode error}</div>")
                |> Option.defaultValue ""

            drawn.Prompt, drawn.Seed, timings + gpu, error
        | None ->
            let style = Illustrate.styleFor sheet.Style world.Bible
            let place = World.tryLocation world.PartyLocation world

            Illustrate.pagePrompt style shot place cast,
            Illustrate.pageSeed sheet.Story page.Number,
            "",
            "<div class=note>prompt and seed recomputed (no drawn.jsonl)</div>"

    let picture =
        if sheet.HasImage image then
            $"<img src='{encode (sheet.Prefix + image)}' width=512>"
        else
            "<div class=missing>not drawn</div>"

    let onThisPage (question: Vision.Question) = question.Image = image && question.Page = Some page.Number

    let figures =
        find sheet (fun question -> onThisPage question && question.Kind = Vision.Figures)
        |> List.map (fun (question, answer) ->
            let count = answer.Count |> Option.map string |> Option.defaultValue "?"
            let flip = if sheet.Flipped.Contains(Vision.keyOf question) then " ≠" else ""
            let fewer = answer.Count |> Option.exists (fun count -> count < cast.Length)
            let cls = if fewer then "no" else "yes"
            $"<div>figures counted: <span class={cls}>{count}{flip}</span> for a cast of {cast.Length}</div>")
        |> String.concat ""

    let members =
        cast
        |> List.map (fun character ->
            let id = Some(Id.character character.Id)

            let forMember (question: Vision.Question) =
                onThisPage question && question.Character = id && not question.Control

            let present =
                find sheet (fun question -> forMember question && question.Kind = Vision.Present)
                |> List.map (fun answer -> $" present {mark sheet.Flipped answer}")
                |> String.concat ""

            $"<div class=member><b>{encode character.Name}</b>{present}<ul>{attributeList sheet character forMember}</ul></div>")
        |> String.concat ""

    let input = if page.Input = "" then "(opening)" else page.Input

    $"""<figure class=page>{picture}<figcaption><b>Page {page.Number}</b> <i>{encode input}</i><br>
<b>Shot:</b> {encode shot.Shot} {encode shot.Mood}<br><b>Seed</b> {seed}{(if timings = "" then "" else "; " + encode timings)}{note}
<details><summary>prompt</summary>{encode prompt}</details>{figures}{members}</figcaption></figure>"""

let private style =
    "<style>body{font:14px/1.4 sans-serif;margin:16px;background:#faf7f0;color:#222}.row{display:flex;flex-wrap:wrap;gap:16px}figure{margin:0;background:#fff;padding:8px;border:1px solid #ddd}.portrait{width:300px}.page{width:520px}ul{margin:4px 0;padding-left:18px}.yes{color:#16602a}.no{color:#a12020}.none{color:#888}.missing{width:192px;height:120px;background:#eee;display:flex;align-items:center;justify-content:center;color:#888}.note,.control{font-size:12px;color:#666}.member{margin-top:6px}table{border-collapse:collapse}td,th{border:1px solid #ccc;padding:3px 8px;text-align:left}details{font-size:12px}</style>"

/// One line per metric.
let metricRows (metrics: Vision.ImageMetrics) =
    [ "CastAccurate (headline)", metrics.CastAccurate
      "Recognisable", metrics.Recognisable
      "PageChecklist", metrics.PageChecklist
      "PortraitChecklist", metrics.PortraitChecklist
      "PortraitToPage", metrics.PortraitToPage
      "CastExact", metrics.CastExact
      "CastFewer (fault)", metrics.CastFewer
      "CastMore", metrics.CastMore
      "JudgeFalseYes Present (control)", metrics.JudgeFalseYesPresent
      "JudgeFalseYes Shown (control)", metrics.JudgeFalseYesShown
      "Unanswered", metrics.Unanswered ]

let private metricTable (metrics: Vision.ImageMetrics) =
    let rows =
        metricRows metrics
        |> List.map (fun (name, ratio) -> $"<tr><td>{name}</td><td>{encode (Stats.format ratio)}</td></tr>")
        |> String.concat ""

    let usable =
        match metrics.Usable with
        | Vision.Usable -> ""
        | Vision.NoControls -> "<p>Usable: n/a (no controls in this set).</p>"
        | Vision.NotUsable ->
            "<p class=no>Not usable: too many unanswered, or the control says yes too often or never answered.</p>"

    $"<table>{rows}</table>{usable}"

/// The contact sheet of one scenario's story.
let storySheet (sheet: StorySheet) =
    let world = Evolve.ofPages sheet.Pages

    let characters =
        world.Characters.Values |> Seq.sortBy (fun character -> Id.character character.Id) |> List.ofSeq

    let summary =
        if sheet.Answers.IsEmpty then
            "<p>Not judged yet.</p>"
        else
            metricTable (Vision.scoreWith sheet.Design sheet.Answers)

    String.concat
        ""
        [ $"<!doctype html><meta charset=utf-8><title>{encode sheet.Scenario}: pictures</title>{style}"
          $"<p><a href='index.html'>all scenarios</a></p><h1>{encode sheet.Scenario}</h1><p>{encode world.Bible.Title}; story {encode sheet.Story}; ✓/✗ with P(yes), ≠ = the verdict changed between repeats.</p>"
          summary
          "<h2>Characters</h2><div class=row>"
          characters |> List.map (portraitFigure sheet) |> String.concat ""
          "</div><h2>Pages</h2><div class=row>"
          sheet.Pages |> List.map (pageFigure sheet) |> String.concat ""
          "</div>" ]

/// The index: every scenario's sheet, and the run's metrics when judged.
let index
    (title: string)
    (scenarios: (string * Vision.ImageMetrics option) list)
    (overall: Vision.ImageMetrics option)
    =
    let rows =
        scenarios
        |> List.map (fun (scenario, metrics) ->
            let cells =
                match metrics with
                | Some metrics ->
                    [ metrics.CastAccurate; metrics.Recognisable; metrics.PageChecklist; metrics.PortraitChecklist ]
                    |> List.map (fun ratio -> $"<td>{encode (Stats.format ratio)}</td>")
                    |> String.concat ""
                | None -> "<td colspan=4>not judged</td>"

            $"<tr><td><a href='{encode scenario}.html'>{encode scenario}</a></td>{cells}</tr>")
        |> String.concat ""

    String.concat
        ""
        [ $"<!doctype html><meta charset=utf-8><title>{encode title}</title>{style}<h1>{encode title}</h1>"
          overall |> Option.map metricTable |> Option.defaultValue "<p>Not judged yet.</p>"
          "<h2>Scenarios</h2><table><tr><th>scenario</th><th>CastAccurate</th><th>Recognisable</th><th>PageChecklist</th><th>PortraitChecklist</th></tr>"
          rows
          "</table>" ]
