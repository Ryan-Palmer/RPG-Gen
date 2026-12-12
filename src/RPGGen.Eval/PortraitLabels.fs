/// `images label <run>` (#114; docs/evals.md "Portrait labels"): a local page where Ryan answers yes / no / can't
/// tell on every portrait-only question of a run's portraits, plus a few controls, saved on every click straight
/// into the calibration file's shape (evals/images/calibration-portraits.json).
module RPGGen.Eval.PortraitLabels

open System
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Sockets
open System.Text
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Engine
open RPGGen.Eval.Vision

/// One question on the page: the calibration item it fills, and the portrait's own character, named on the page
/// (a control is about another character, but is asked about the one drawn).
type LabelQuestion =
    { Item: CalibrationItem; Owner: string }

/// Controls on the page: enough to show a labeller who says yes too easily, few enough not to slow him down.
let controlCount = 8

/// The answers the page sends; "" is unanswered.
let allowedAnswers = set [ ""; "yes"; "no"; "unsure" ]

let private itemOf (run: string) (control: bool) (question: Question) =
    { Run = run
      Scenario = question.Scenario
      Story = question.Story
      Image = question.Image
      Character = question.Character |> Option.defaultValue ""
      Name = question.Name |> Option.defaultValue ""
      Attribute = question.Attribute |> Option.defaultValue ""
      Answer = ""
      Control = if control then Some true else None }

let private shownOnPortrait (question: Question) = question.Kind = Shown && question.Page.IsNone

let private portraitOnly (question: Question) =
    shownOnPortrait question && question.Attribute |> Option.exists Checklist.portraitOnly

/// Hair, beards and eyes: every figure has some, so another character's ("short copper-red hair") may honestly be
/// yes on this portrait. A control is a mark or a thing (a scar, a pendant, a mace at the hip), clearly absent.
let private everyoneHas =
    set
        [ "hair"
          "hairline"
          "beard"
          "beards"
          "moustache"
          "mustache"
          "sideburns"
          "braid"
          "braids"
          "locks"
          "eye"
          "eyes" ]

/// A portrait-only attribute fit to be a control: no word for hair, beard or eyes.
let fairControl (attribute: string) =
    Checklist.portraitOnly attribute
    && attribute.ToLowerInvariant().Split([| ' '; '-'; ',' |], StringSplitOptions.RemoveEmptyEntries)
       |> Array.forall (everyoneHas.Contains >> not)

/// The questions for Ryan from a run's questions (`Vision.questions`): every portrait-only Shown question on each
/// portrait (with `everyAttribute`, every Shown question on each portrait), except those already answered yes or no
/// in `answered`, and `controlCount` controls (one `fairControl` attribute of the portrait's control character, on
/// at most one per portrait, chosen by a fixed hash). Grouped by portrait in the run's order, the questions of one
/// portrait in a fixed shuffled order (so a control is not last).
let labelQuestions (run: string) (everyAttribute: bool) (questions: Question list) (answered: CalibrationItem list) =
    let alreadyAnswered =
        answered
        |> List.filter (fun item ->
            item.Run = run
            && (item.Answer.Trim().ToLowerInvariant() = "yes" || item.Answer.Trim().ToLowerInvariant() = "no"))
        |> List.map calibrationKey
        |> Set.ofList

    let images =
        questions
        |> List.filter (fun question -> question.Page.IsNone)
        |> List.map (fun question -> question.Story, question.Image)
        |> List.distinct

    let owners =
        questions
        |> List.filter (fun question -> question.Page.IsNone && not question.Control)
        |> List.choose (fun question ->
            question.Name |> Option.map (fun name -> (question.Story, question.Image), name))
        |> Map.ofList

    let ownerOf (story: string, image: string) =
        owners.TryFind(story, image) |> Option.defaultValue (Path.GetFileNameWithoutExtension image)

    let own =
        questions
        |> List.filter (fun question ->
            not question.Control && (if everyAttribute then shownOnPortrait question else portraitOnly question))
        |> List.map (itemOf run false)
        |> List.filter (calibrationKey >> alreadyAnswered.Contains >> not)

    let controls =
        questions
        |> List.filter (fun question ->
            shownOnPortrait question && question.Control && question.Attribute |> Option.exists fairControl)
        |> List.groupBy (fun question -> question.Story, question.Image)
        |> List.map (fun ((story, image), group) ->
            group
            |> List.minBy (fun question ->
                Illustrate.seedOf [ "label-control"; story; image; question.Attribute |> Option.defaultValue "" ]))
        |> List.sortBy (fun question -> Illustrate.seedOf [ "label-control-pick"; question.Story; question.Image ])
        |> List.truncate controlCount
        |> List.map (itemOf run true)

    let all = own @ controls

    images
    |> List.collect (fun (story, image) ->
        all
        |> List.filter (fun item -> item.Story = story && item.Image = image)
        |> List.sortBy (fun item -> Illustrate.seedOf [ "label-order"; story; image; item.Character; item.Attribute ])
        |> List.map (fun item ->
            { Item = item
              Owner = ownerOf (story, image) }))

/// The page's questions with the answers saved earlier (same run and question), so a closed tab loses nothing.
let withSaved (saved: CalibrationItem list) (questions: LabelQuestion list) =
    let answers =
        saved
        |> List.map (fun item -> (item.Run, calibrationKey item, isControl item), item.Answer)
        |> Map.ofList

    questions
    |> List.map (fun question ->
        let key = question.Item.Run, calibrationKey question.Item, isControl question.Item

        match answers.TryFind key with
        | Some answer when allowedAnswers.Contains answer ->
            { question with
                Item = { question.Item with Answer = answer } }
        | _ -> question)

/// The answers the page posted (one per question, in order) applied to the questions: the items to save.
let applyAnswers (questions: LabelQuestion list) (posted: string list) =
    result {
        do!
            (posted.Length = questions.Length)
            |> Result.requireTrue $"expected {questions.Length} answers, got {posted.Length}"

        let! answers =
            posted
            |> List.traverseResultM (fun answer ->
                let plain = answer.Trim().ToLowerInvariant()

                if allowedAnswers.Contains plain then Ok plain else Error $"not an answer: {answer}")

        return List.map2 (fun question answer -> { question.Item with Answer = answer }) questions answers
    }

let private labelKey (item: CalibrationItem) = item.Run, calibrationKey item, isControl item

/// The file's new content: the page's items, and every item already in the file that the page does not ask (another
/// run's, or this run's from a page with other questions, such as `--all`), kept as it was.
let fileItems (saved: CalibrationItem list) (items: CalibrationItem list) =
    let onPage = items |> List.map labelKey |> Set.ofList
    (saved |> List.filter (labelKey >> onPage.Contains >> not)) @ items

/// "No" answers that count towards the 15 of docs/evals.md (controls left out).
let noCount (items: CalibrationItem list) =
    items |> List.filter (fun item -> not (isControl item) && item.Answer = "no") |> List.length

/// The "no" count the page asks for: 15 real ones, plus the controls (the page counts every "no" and must not say
/// which questions are controls).
let pageNoTarget (questions: LabelQuestion list) = 15 + (questions |> List.filter (_.Item >> isControl) |> List.length)

/// The images on the page, in order: (story, image) pairs; a question's picture is its index here.
let imagesOf (questions: LabelQuestion list) =
    questions |> List.map (fun question -> question.Item.Story, question.Item.Image) |> List.distinct

/// JSON for a <script> block: no "</" can end it early.
let private scriptJson (value: 'T) = JsonSerializer.Serialize(value, Json.options).Replace("</", "<\\/")

/// The label page: one question at a time on its portrait; Yes (Y), No (N), Can't tell (C), Back (B or Left), Skip
/// (Right); progress and the running count of "no" answers; every click is posted to /answers. The judge's answers
/// and which questions are controls are not on it. `imageUrl` gives the n-th image's address. `noTarget` is the "no"
/// count to aim for; None hides the count (planted faults: the labeller must not be steered towards "no").
let page
    (title: string)
    (target: string)
    (noTarget: int option)
    (questions: LabelQuestion list)
    (imageUrl: int -> string)
    =
    let images = imagesOf questions

    let data =
        {| Title = title
           Target = target
           NoTarget = noTarget
           Images = images |> List.mapi (fun index _ -> imageUrl index)
           Questions =
            questions
            |> List.map (fun question ->
                {| Image = images |> List.findIndex ((=) (question.Item.Story, question.Item.Image))
                   Story = question.Item.Story
                   Owner = question.Owner
                   Attribute = question.Item.Attribute
                   Answer = question.Item.Answer |}) |}

    let encode (text: string) = WebUtility.HtmlEncode text

    $$"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{{encode title}}</title>
<style>
  :root { --bg: #f6f5f2; --panel: #ffffff; --ink: #1f1f1f; --muted: #6b6b6b; --line: #dddad3;
          --yes: #2f7d4f; --no: #b23b3b; --unsure: #7a6a2a; --accent: #2f5d8a; }
  @media (prefers-color-scheme: dark) {
    :root { --bg: #161616; --panel: #1f1f1f; --ink: #ececec; --muted: #9a9a9a; --line: #333;
            --yes: #4fae75; --no: #e06c6c; --unsure: #c8b25a; --accent: #6fa0d0; }
  }
  * { box-sizing: border-box; }
  body { margin: 0; background: var(--bg); color: var(--ink); font: 16px/1.45 system-ui, sans-serif; }
  main { display: grid; grid-template-columns: minmax(0, 1fr) 420px; gap: 24px; padding: 16px; height: 100vh; }
  @media (max-width: 900px) { main { grid-template-columns: 1fr; height: auto; } }
  .picture { display: flex; align-items: center; justify-content: center; min-height: 0; }
  .picture img { max-width: 100%; max-height: calc(100vh - 32px); border-radius: 6px; border: 1px solid var(--line); }
  .panel { background: var(--panel); border: 1px solid var(--line); border-radius: 8px; padding: 20px;
           display: flex; flex-direction: column; gap: 16px; align-self: start; }
  h1 { font-size: 15px; font-weight: 600; margin: 0; color: var(--muted); }
  .where { color: var(--muted); font-size: 14px; }
  .question { font-size: 22px; line-height: 1.35; min-height: 3em; }
  .question b { font-weight: 650; }
  .buttons { display: grid; grid-template-columns: 1fr 1fr 1fr; gap: 8px; }
  button { font: inherit; padding: 12px 8px; border-radius: 6px; border: 1px solid var(--line);
           background: var(--bg); color: var(--ink); cursor: pointer; }
  button kbd { font-size: 12px; color: var(--muted); margin-left: 4px; }
  button.yes { border-color: var(--yes); } button.no { border-color: var(--no); } button.unsure { border-color: var(--unsure); }
  button.chosen.yes { background: var(--yes); color: #fff; } button.chosen.no { background: var(--no); color: #fff; }
  button.chosen.unsure { background: var(--unsure); color: #fff; }
  button.chosen kbd { color: inherit; }
  .nav { display: flex; gap: 8px; } .nav button { flex: 1; padding: 8px; font-size: 14px; }
  .counts { display: grid; grid-template-columns: 1fr 1fr; gap: 6px 12px; font-size: 14px; }
  .counts strong { font-variant-numeric: tabular-nums; }
  .bar { height: 6px; background: var(--line); border-radius: 3px; overflow: hidden; }
  .bar div { height: 100%; background: var(--accent); width: 0; }
  .status { font-size: 13px; color: var(--muted); min-height: 1.4em; }
  .status.error { color: var(--no); }
  .finish { background: var(--accent); color: #fff; border-color: var(--accent); }
  .help { font-size: 13px; color: var(--muted); margin: 0; }
  .help code { word-break: break-all; }
</style>
</head>
<body>
<main>
  <div class="picture"><img id="picture" alt="portrait"></div>
  <section class="panel">
    <h1 id="title"></h1>
    <div class="where" id="where"></div>
    <div class="question" id="question"></div>
    <div class="buttons">
      <button class="yes" data-answer="yes">Yes<kbd>Y</kbd></button>
      <button class="no" data-answer="no">No<kbd>N</kbd></button>
      <button class="unsure" data-answer="unsure">Can't tell<kbd>C</kbd></button>
    </div>
    <div class="nav">
      <button id="back">&larr; Back<kbd>B</kbd></button>
      <button id="skip">Skip &rarr;</button>
    </div>
    <div class="bar"><div id="bar"></div></div>
    <div class="counts">
      <span>Answered</span><strong id="answered"></strong>
      <span id="noes-label">"No" answers</span><strong id="noes"></strong>
      <span>Can't tell</span><strong id="unsure"></strong>
    </div>
    <div class="status" id="status"></div>
    <button class="finish" id="finish">Finish and close the server</button>
    <p class="help">Answer by eye: is this clearly drawn on the named figure? Every click is saved to <code id="target"></code>.</p>
  </section>
</main>
<script>
const data = {{scriptJson data}};
const answers = data.Questions.map(q => q.Answer || "");
let current = Math.max(0, answers.indexOf(""));
const $ = id => document.getElementById(id);
$("title").textContent = data.Title;
$("target").textContent = data.Target;
document.title = data.Title;

function escape(text) {
  return text.replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}

function render() {
  if (data.Questions.length === 0) { $("question").textContent = "No questions."; return; }
  const q = data.Questions[current];
  const picture = $("picture");
  if (picture.getAttribute("src") !== data.Images[q.Image]) picture.setAttribute("src", data.Images[q.Image]);
  const onImage = data.Questions.filter(other => other.Image === q.Image);
  const position = data.Questions.slice(0, current + 1).filter(other => other.Image === q.Image).length;
  $("where").textContent = `Question ${current + 1} of ${data.Questions.length} · portrait ${q.Image + 1} of ${data.Images.length} (${q.Story}), ${position} of ${onImage.length} here`;
  $("question").innerHTML = `Is this shown on <b>${escape(q.Owner)}</b>: <b>${escape(q.Attribute)}</b>?`;
  document.querySelectorAll("[data-answer]").forEach(button =>
    button.classList.toggle("chosen", button.dataset.answer === answers[current]));
  const answered = answers.filter(a => a !== "").length;
  $("answered").textContent = `${answered} / ${answers.length}`;
  const noes = answers.filter(a => a === "no").length;
  $("noes").textContent = `${noes} (aim for ${data.NoTarget})`;
  if (data.NoTarget === undefined || data.NoTarget === null) { $("noes").hidden = true; $("noes-label").hidden = true; }
  $("unsure").textContent = answers.filter(a => a === "unsure").length;
  $("bar").style.width = `${answers.length ? 100 * answered / answers.length : 0}%`;
  const next = data.Questions[current + 1];
  if (next) new Image().src = data.Images[next.Image];
}

async function save() {
  try { localStorage.setItem("rpggen-labels:" + data.Title, JSON.stringify(answers)); } catch (e) {}
  try {
    const response = await fetch("/answers", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(answers) });
    const text = await response.text();
    $("status").textContent = response.ok ? text : "Not saved: " + text;
    $("status").classList.toggle("error", !response.ok);
  } catch (error) {
    $("status").textContent = "Not saved (is the command still running?): " + error;
    $("status").classList.add("error");
  }
}

function answer(value) {
  answers[current] = value;
  save();
  const after = answers.findIndex((a, index) => index > current && a === "");
  if (after >= 0) current = after;
  else if (current < answers.length - 1) current += 1;
  render();
}

function move(step) {
  current = Math.min(answers.length - 1, Math.max(0, current + step));
  render();
}

document.querySelectorAll("[data-answer]").forEach(button =>
  button.addEventListener("click", () => answer(button.dataset.answer)));
$("back").addEventListener("click", () => move(-1));
$("skip").addEventListener("click", () => move(1));
$("finish").addEventListener("click", async () => {
  await save();
  try { await fetch("/done", { method: "POST", headers: { "Content-Type": "application/json" }, body: "{}" }); } catch (e) {}
  $("status").textContent = "Saved. The command has stopped; you can close this tab.";
});
document.addEventListener("keydown", event => {
  if (event.ctrlKey || event.altKey || event.metaKey) return;
  const key = event.key.toLowerCase();
  if (key === "y") answer("yes");
  else if (key === "n") answer("no");
  else if (key === "c" || key === "u") answer("unsure");
  else if (key === "b" || key === "arrowleft" || key === "backspace") { event.preventDefault(); move(-1); }
  else if (key === "arrowright") move(1);
});
render();
</script>
</body>
</html>
"""

// ---------- The local server ----------

/// The default port: not one of the project's (5080 app, 5081 fake, 1234, 8188, 8766, 18888, 4317).
let defaultPort = 5091

let private freePort () =
    let probe = new TcpListener(IPAddress.Loopback, 0)
    probe.Start()
    let port = (probe.LocalEndpoint :?> IPEndPoint).Port
    probe.Stop()
    port

let private tryListen (port: int) =
    let listener = new HttpListener()
    listener.Prefixes.Add $"http://127.0.0.1:{port}/"

    try
        listener.Start()
        Some listener
    with :? HttpListenerException ->
        (listener :> IDisposable).Dispose()
        None

/// A listener on 127.0.0.1: the asked port, or (when it is taken) a free one.
let listen (port: int) =
    match tryListen port with
    | Some listener -> Ok(listener, port)
    | None ->
        let other = freePort ()

        match tryListen other with
        | Some listener -> Ok(listener, other)
        | None -> Error $"could not listen on 127.0.0.1:{port} or 127.0.0.1:{other}"

let private respond (context: HttpListenerContext) (status: int) (contentType: string) (body: byte array) =
    task {
        let response = context.Response
        response.StatusCode <- status
        response.ContentType <- contentType
        response.ContentLength64 <- int64 body.Length
        response.Headers.Add("Cache-Control", "no-store")
        do! response.OutputStream.WriteAsync(body, 0, body.Length)
        response.Close()
    }

let private text (context: HttpListenerContext) (status: int) (message: string) =
    respond context status "text/plain; charset=utf-8" (Encoding.UTF8.GetBytes message)

/// Write the file whole, through a temporary file, so a crash never leaves half of it.
let writeItems (file: string) (items: CalibrationItem list) =
    Path.GetDirectoryName file |> Option.ofObj |> Option.iter (Directory.CreateDirectory >> ignore)
    let temporary = file + ".tmp"
    File.WriteAllText(temporary, JsonSerializer.Serialize(items, Runner.reportOptions))
    File.Move(temporary, file, true)

let readItems (file: string) =
    if File.Exists file then
        Json.deserialize<CalibrationItem list>(File.ReadAllText file)
        |> Result.mapError (sprintf "%s: %s" file)
    else
        Ok []

let private summary (items: CalibrationItem list) =
    let count (answer: string) = items |> List.filter (fun item -> item.Answer = answer) |> List.length

    let yes, no, unsure, unanswered = count "yes", count "no", count "unsure", count ""
    $"Saved {items.Length - unanswered} of {items.Length}: {yes} yes, {no} no, {unsure} can't tell"

/// The line printed when the command stops (not on the page, which must not say which questions are controls): the
/// "no" answers that count and the labeller on the controls.
let exitSummary (items: CalibrationItem list) =
    let controls = labellerFalseYes items

    $"{summary items}; \"no\" answers that count: {noCount items} (15 needed); controls: yes on {controls.Hits} of {controls.Of} answered"

/// Serve the page until Finish (POST /done) or Ctrl+C. GET / is the page (with the answers saved so far), GET
/// /image/<n> the n-th portrait, POST /answers (JSON, one answer per question) writes the file.
let serve
    (listener: HttpListener)
    (title: string)
    (file: string)
    (run: string)
    (noTarget: int option)
    (questions: LabelQuestion list)
    (imageFile: string * string -> string)
    =
    task {
        use stop = new CancellationTokenSource()
        let images = imagesOf questions

        let current () = readItems file |> Result.map (fun saved -> saved, withSaved saved questions)

        let handle (context: HttpListenerContext) =
            task {
                let request = context.Request
                let path = request.Url |> Option.ofObj |> Option.map _.AbsolutePath |> Option.defaultValue "/"

                let isJson =
                    (request.ContentType |> Option.ofObj |> Option.defaultValue "").StartsWith "application/json"

                match request.HttpMethod, path with
                | "GET", "/" ->
                    match current () with
                    | Ok(_, shown) ->
                        let html = page title file noTarget shown (fun index -> $"/image/{index}")
                        do! respond context 200 "text/html; charset=utf-8" (Encoding.UTF8.GetBytes html)
                    | Error error -> do! text context 500 error
                | "GET", image when image.StartsWith "/image/" ->
                    match Int32.TryParse(image.Substring "/image/".Length) with
                    | true, index when index >= 0 && index < images.Length ->
                        do! respond context 200 "image/png" (File.ReadAllBytes(imageFile images[index]))
                    | _ -> do! text context 404 "no such image"
                | "POST", "/answers" when isJson ->
                    use reader = new StreamReader(request.InputStream, Encoding.UTF8)
                    let! body = reader.ReadToEndAsync()

                    let saved =
                        result {
                            let! posted = Json.deserialize<string list> body
                            let! items = applyAnswers questions posted
                            let! earlier = readItems file
                            let all = fileItems earlier items
                            writeItems file all
                            return items
                        }

                    match saved with
                    | Ok items -> do! text context 200 (summary items)
                    | Error error -> do! text context 400 error
                | "POST", "/done" when isJson ->
                    do! text context 200 "stopping"
                    stop.Cancel()
                | _ -> do! text context 404 "not found"
            }

        use _ = stop.Token.Register(fun () -> listener.Stop())

        Console.CancelKeyPress.Add(fun event ->
            event.Cancel <- true
            stop.Cancel())

        while not stop.IsCancellationRequested do
            try
                let! context = listener.GetContextAsync()

                try
                    do! handle context
                with error ->
                    eprintfn "label page: %s" error.Message
            with
            | :? HttpListenerException
            | :? ObjectDisposedException
            | :? InvalidOperationException when stop.IsCancellationRequested -> ()

        listener.Close()

        match readItems file with
        | Ok saved ->
            printfn "%s; written to %s" (exitSummary (saved |> List.filter (fun item -> item.Run = run))) file
            return 0
        | Error error ->
            eprintfn "%s" error
            return 1
    }

/// `images label <run> [--all] [--out <file>] [--port N] [--no-open]`: the questions of the run's portraits, served on
/// 127.0.0.1, answers saved to `file` on every click. Opens the browser unless `--no-open`.
let run
    (source: Images.Source)
    (everyAttribute: bool)
    (answered: CalibrationItem list)
    (file: string)
    (port: int)
    (openBrowser: bool)
    =
    task {
        let built =
            result {
                let! questions =
                    source.Stories
                    |> List.traverseResultM (fun entry ->
                        Store.load source.Root entry.Story
                        |> Result.map (fun story ->
                            let hasImage (relative: string) =
                                File.Exists(
                                    Path.Combine(
                                        Store.folder source.Root entry.Story,
                                        relative.Replace('/', Path.DirectorySeparatorChar)
                                    )
                                )

                            Vision.questions entry.Scenario entry.Story story.Pages (fun _ -> None) hasImage))
                    |> Result.map List.concat

                let questions = labelQuestions source.RunId everyAttribute questions answered
                do! (not questions.IsEmpty) |> Result.requireTrue "no portrait-only questions on this run's portraits"
                let! listening = listen port
                return questions, listening
            }

        match built with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok(questions, (listener, port)) ->
            let url = $"http://127.0.0.1:{port}/"
            let controls = questions |> List.filter (_.Item >> isControl) |> List.length

            printfn
                "%d questions on %d portraits (%d of them controls); answers saved to %s on every click."
                questions.Length
                (imagesOf questions).Length
                controls
                file

            printfn "Open %s ; press Finish on the page (or Ctrl+C here) to stop." url

            if openBrowser then
                try
                    Process.Start(ProcessStartInfo(url, UseShellExecute = true)) |> ignore
                with error ->
                    eprintfn "could not open a browser (%s); open %s by hand" error.Message url

            let imageFile (story: string, image: string) =
                Path.Combine(Store.folder source.Root story, image.Replace('/', Path.DirectorySeparatorChar))

            return!
                serve
                    listener
                    $"Portrait labels: {source.RunId}"
                    file
                    source.RunId
                    (Some(pageNoTarget questions))
                    questions
                    imageFile
    }
