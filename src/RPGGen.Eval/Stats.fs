module RPGGen.Eval.Stats

/// A proportion with its Wilson 95% interval.
type Ratio =
    { Hits: int
      Of: int
      Rate: float
      Low: float
      High: float }

let ratio (hits: int) (total: int) =
    if total = 0 then
        { Hits = 0
          Of = 0
          Rate = nan
          Low = nan
          High = nan }
    else
        let zScore = 1.96
        let rate = float hits / float total
        let count = float total
        let denom = 1.0 + zScore * zScore / count
        let centre = (rate + zScore * zScore / (2.0 * count)) / denom
        let half = zScore * sqrt (rate * (1.0 - rate) / count + zScore * zScore / (4.0 * count * count)) / denom

        { Hits = hits
          Of = total
          Rate = rate
          Low = max 0.0 (centre - half)
          High = min 1.0 (centre + half) }

let percentile (fraction: float) (values: float list) =
    match List.sort values with
    | [] -> nan
    | sorted ->
        let rank = fraction * float (sorted.Length - 1)
        let lower = int (floor rank)
        let upper = int (ceil rank)
        sorted[lower] + (sorted[upper] - sorted[lower]) * (rank - float lower)

let median values = percentile 0.5 values

let mean (values: float list) = if values.IsEmpty then nan else List.average values

let format (ratio: Ratio) =
    if ratio.Of = 0 then
        "n/a"
    else
        sprintf
            "%.0f%% (%d/%d, 95%% CI %.0f–%.0f%%)"
            (100.0 * ratio.Rate)
            ratio.Hits
            ratio.Of
            (100.0 * ratio.Low)
            (100.0 * ratio.High)
