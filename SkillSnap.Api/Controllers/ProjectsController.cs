using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkillSnap.Api.Models;

namespace SkillSnap.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly SkillSnapContext _context;

    public ProjectsController(SkillSnapContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Project>>> GetProjects()
    {
        return await _context.Projects.AsNoTracking().ToListAsync();
    }

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<Project>> AddProject(Project project)
    {
        if (!await _context.PortfolioUsers.AnyAsync(user => user.Id == project.PortfolioUserId))
        {
            return BadRequest($"Portfolio user {project.PortfolioUserId} does not exist.");
        }

        project.PortfolioUser = null;
        _context.Projects.Add(project);
        await _context.SaveChangesAsync();

        return Ok(project);
    }
}
