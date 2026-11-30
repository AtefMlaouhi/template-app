using System.Reflection;

namespace Egma.Template.Architecture.Tests;

using Application.Marker;
using Domain.Marker;
using Infrastructure.Marker;
using Api.Marker;

public abstract class BaseTests
{
    public static Assembly ApplicationAssembly => typeof(IAssemblyMarkerApplication).Assembly;
    public static Assembly DomainAssembly => typeof(IAssemblyMarkerDomain).Assembly;
    public static Assembly InfrastructureAssembly => typeof(IAssemblyMarkerInfrastructure).Assembly;
    public static Assembly PresentationAssembly => typeof(IAssemblyMarkerPresentation).Assembly;
}
