using System.ComponentModel.DataAnnotations;

namespace BankCore.Application.DTOs;

public record CustomerReadDto(
    int Id,
    string FullName,
    string Email,
    string Phone,
    DateTime CreatedAt,
    int AccountCount);

public record CreateCustomerDto(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress, StringLength(150)] string Email,
    [Required, StringLength(30)] string Phone);

public record UpdateCustomerDto(
    [Required, StringLength(150)] string FullName,
    [Required, StringLength(30)] string Phone);
