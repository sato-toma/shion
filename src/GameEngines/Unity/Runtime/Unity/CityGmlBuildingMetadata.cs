#nullable enable

using Shion.CityGML.Core;
using UnityEngine;

namespace Shion.CityGML.Unity
{
    public sealed class CityGmlBuildingMetadata : MonoBehaviour
    {
        [SerializeField] private string featureId = string.Empty;
        [SerializeField] private string sourceCrs = string.Empty;
        [SerializeField] private CityGmlLod lod;
        [SerializeField] private double measuredHeight;
        [SerializeField] private string measuredHeightUnit = string.Empty;
        [SerializeField] private string usage = string.Empty;
        [SerializeField] private int yearOfConstruction;

        public string FeatureId => featureId;

        public string SourceCrs => sourceCrs;

        public CityGmlLod Lod => lod;

        public double MeasuredHeight => measuredHeight;

        public string MeasuredHeightUnit => measuredHeightUnit;

        public string Usage => usage;

        public int YearOfConstruction => yearOfConstruction;

        internal void Initialize(CityGmlBuildingFeature feature)
        {
            featureId = feature.FeatureId;
            sourceCrs = feature.SourceCrs;
            lod = feature.Lod;
            measuredHeight = feature.Attributes.MeasuredHeight;
            measuredHeightUnit = feature.Attributes.MeasuredHeightUnit;
            usage = feature.Attributes.Usage;
            yearOfConstruction = feature.Attributes.YearOfConstruction;
        }
    }
}
