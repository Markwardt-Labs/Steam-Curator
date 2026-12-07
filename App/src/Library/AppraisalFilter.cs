namespace Markwardt.SteamCurator;

/// <summary>The choice of appraisals that listed games may have.</summary>
internal interface IAppraisalFilter : IChoiceFilter<AppraisalRange>
{
    /// <summary>Gets what can be picked as either limit: no limit, then the appraisals from lowest to highest.</summary>
    IReadOnlyList<string> Options { get; }

    /// <summary>Gets or sets which of <see cref="Options"/> is the lowest allowed.</summary>
    int MinimumIndex { get; set; }

    /// <summary>Gets or sets which of <see cref="Options"/> is the highest allowed.</summary>
    int MaximumIndex { get; set; }
}

/// <inheritdoc cref="IAppraisalFilter" />
internal sealed class AppraisalFilter : ChoiceFilter<AppraisalRange>, IAppraisalFilter
{
    /// <summary>Initializes a new instance of the <see cref="AppraisalFilter"/> class.</summary>
    public AppraisalFilter()
        : base(new())
    {
        foreach (Appraisal appraisal in Enum.GetValues<Appraisal>().Reverse())
        {
            AppraisalRange only = new() { Minimum = appraisal, Maximum = appraisal };
            Offer(appraisal.ToString(), x => x == only, x => x == only ? new() : only);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Options { get; } = ["Any", .. Enum.GetValues<Appraisal>().Select(x => x.ToString())];

    // The appraisals are numbered from one, which leaves the first option for no limit.
    /// <inheritdoc />
    public int MinimumIndex
    {
        get => (int)(Value.Minimum ?? 0);
        set
        {
            // A control that is being taken down picks nothing, which must not clear the filter.
            if (value >= 0)
            {
                Enter(Value with { Minimum = At(value) });
            }
        }
    }

    /// <inheritdoc />
    public int MaximumIndex
    {
        get => (int)(Value.Maximum ?? 0);
        set
        {
            if (value >= 0)
            {
                Enter(Value with { Maximum = At(value) });
            }
        }
    }

    /// <inheritdoc />
    public override string Summary => (Value.Minimum, Value.Maximum) switch
    {
        (null, null) => string.Empty,
        (Appraisal low, null) => $"{low} Or Higher",
        (null, Appraisal high) => $"{high} Or Lower",
        (Appraisal low, Appraisal high) => low == high ? $"{low}" : $"{low} To {high}"
    };

    private Appraisal? At(int index)
        => index == 0 ? null : (Appraisal)index;
}
