module RPGGen.Eval.Stats

/// A proportion with its Wilson 95% interval.
type Ratio =
    { Hits: int
      Of: int
      Rate: float
      Low: float
      High: float }

let ratio (hits: int) (n: int) =
    if n = 0 then
        { Hits = 0; Of = 0; Rate = nan; Low = nan; High = nan }
    else
        let z = 1.96
        let p = float hits / float n
        let nf = float n
        let denom = 1.0 + z * z / nf
        let centre = (p + z * z / (2.0 * nf)) / denom
        let half = z * sqrt (p * (1.0 - p) / nf + z * z / (4.0 * nf * nf)) / denom

        { Hits = hits
          Of = n
          Rate = p
          Low = max 0.0 (centre - half)
          High = min 1.0 (centre + half) }

let percentile (p: float) (xs: float list) =
    match List.sort xs with
    | [] -> nan
    | sorted ->
        let rank = p * float (sorted.Length - 1)
        let lo = int (floor rank)
        let hi = int (ceil rank)
        sorted[lo] + (sorted[hi] - sorted[lo]) * (rank - float lo)

let median xs = percentile 0.5 xs

let mean (xs: float list) =
    if xs.IsEmpty then nan else List.average xs

let format (r: Ratio) =
    if r.Of = 0 then "n/a"
    else sprintf "%.0f%% (%d/%d, 95%% CI %.0f–%.0f%%)" (100.0 * r.Rate) r.Hits r.Of (100.0 * r.Low) (100.0 * r.High)
