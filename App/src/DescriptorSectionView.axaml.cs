namespace Markwardt.SteamCurator;

/// <summary>A filter section offering some of the descriptors.</summary>
internal sealed partial class DescriptorSectionView : Expander
{
    /// <summary>Initializes a new instance of the <see cref="DescriptorSectionView"/> class.</summary>
    public DescriptorSectionView()
        => InitializeComponent();

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(Expander);
}
