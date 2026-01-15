using FluentValidation;
using FluentValidation.Results;

internal class OptionsPhaseValidator : IValidator
{
    public bool CanValidateInstancesOfType(Type type)
    {
        throw new NotImplementedException();
    }

    public IValidatorDescriptor CreateDescriptor()
    {
        throw new NotImplementedException();
    }

    public IEnumerable<string> Validate(object options)
    {
        var o = (SumoApp.Options.Options)options;

        if (o.Phase < 1 || o.Phase > 2)
            yield return "Phase must be 1 or 2.";
    }

    public ValidationResult Validate(IValidationContext context)
    {
        throw new NotImplementedException();
    }

    public Task<ValidationResult> ValidateAsync(IValidationContext context, CancellationToken cancellation = default)
    {
        throw new NotImplementedException();
    }
}