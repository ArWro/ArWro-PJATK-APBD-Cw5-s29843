using Cw5.Dtos;
using Cw5.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cw5.Controllers;

[ApiController]
[Route("api/patients")]
public class BedAssignmentsController : ControllerBase
{
    private readonly HospitalContext _context;

    public BedAssignmentsController(HospitalContext context)
    {
        _context = context;
    }

    [HttpPost("{pesel}/bedassignments")]
    public async Task<ActionResult<BedAssignmentCreatedDto>> CreateBedAssignment(
        [FromRoute] string pesel,
        [FromBody] CreateBedAssignmentRequestDto request)
    {
        if (request.From is null)
        {
            return BadRequest(new { message = "Pole 'from' jest wymagane." });
        }

        var from = request.From.Value;

        if (request.To.HasValue && request.To.Value <= from)
        {
            return BadRequest(new { message = "Pole 'to' musi być późniejsze niż 'from'." });
        }

        var patientExists = await _context.Patients.AnyAsync(p => p.Pesel == pesel);
        if (!patientExists)
        {
            return NotFound(new { message = $"Pacjent o PESEL {pesel} nie istnieje." });
        }

        var bedType = await _context.BedTypes
            .FirstOrDefaultAsync(bt => bt.Name == request.BedType);

        if (bedType is null)
        {
            return NotFound(new { message = $"Nie znaleziono typu łóżka '{request.BedType}'." });
        }

        var ward = await _context.Wards
            .FirstOrDefaultAsync(w => w.Name == request.Ward);

        if (ward is null)
        {
            return NotFound(new { message = $"Nie znaleziono oddziału '{request.Ward}'." });
        }

        IQueryable<Bed> beds = _context.Beds
            .Where(b => b.BedTypeId == bedType.Id && b.Room.WardId == ward.Id);

        if (request.To.HasValue)
        {
            var to = request.To.Value;

            beds = beds.Where(b =>
                !b.BedAssignments.Any(a =>
                    a.From < to &&
                    from < (a.To ?? DateTime.MaxValue)));
        }
        else
        {
            beds = beds.Where(b =>
                !b.BedAssignments.Any(a =>
                    from < (a.To ?? DateTime.MaxValue)));
        }

        var bed = await beds.FirstOrDefaultAsync();

        if (bed is null)
        {
            return NotFound(new
            {
                message = $"Brak wolnego łóżka typu '{request.BedType}' w oddziale '{request.Ward}' w podanym okresie."
            });
        }

        var assignment = new BedAssignment
        {
            PatientPesel = pesel,
            BedId = bed.Id,
            From = from,
            To = request.To
        };

        _context.BedAssignments.Add(assignment);
        await _context.SaveChangesAsync();

        var response = new BedAssignmentCreatedDto
        {
            Id = assignment.Id,
            PatientPesel = assignment.PatientPesel,
            BedId = assignment.BedId,
            From = assignment.From,
            To = assignment.To
        };

        return StatusCode(StatusCodes.Status201Created, response);
    }
}