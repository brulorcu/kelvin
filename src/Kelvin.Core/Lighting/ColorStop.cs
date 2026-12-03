namespace Kelvin.Core.Lighting;

/// <summary>Renk ölçeğindeki bir durak: bu sıcaklıkta bu renk.</summary>
public sealed record ColorStop(double TempC, Rgb Color);
