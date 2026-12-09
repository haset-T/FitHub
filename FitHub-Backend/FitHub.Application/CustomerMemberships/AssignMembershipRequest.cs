using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using FitHub.Domain.Entities;

namespace FitHub.Application.CustomerMemberships;

public record AssignMembershipRequest(
    int CustomerRecordId,
    int MembershipPackageId,
    [property: JsonRequired]
    [EnumDataType(typeof(PaymentMethod))]
    PaymentMethod PaymentMethod,
    DateOnly? StartDate = null);