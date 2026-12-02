using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using PeopleHub.Data;
using PeopleHub.Data.Entities;
using PeopleHub.Data.Modules.Tasks;
using PeopleHub.Data.Services;
using Xunit;

namespace PeopleHub.IntegrationTests;

public sealed class ModTasksTests : DatabaseTestBase
{
    private static readonly TaskActor Admin = new(null, true);
    private readonly TestData _data;

    public ModTasksTests(DatabaseFixture fixture) : base(fixture) => _data = new TestData(fixture);

    private TaskService Service(PeopleHubDbContext db) => new(db);

    private async Task<Project> AddProjectAsync(Guid managerId)
    {
        await using var db = NewContext();
        var project = new Project
        {
            Code = "P" + Guid.NewGuid().ToString("N")[..8],
            Name = "Project",
            StartDate = new DateOnly(2020, 1, 1),
            ManagerId = managerId,
        };
        db.Projects.Add(project);
        await db.SaveChangesAsync();
        return project;
    }

    private async Task AssignAsync(Guid projectId, Guid employeeId, DateOnly start, DateOnly? end = null)
    {
        await using var db = NewContext();
        db.ProjectAssignments.Add(new ProjectAssignment
        {
            ProjectId = projectId, EmployeeId = employeeId, AllocationPercent = 100, StartDate = start, EndDate = end,
        });
        await db.SaveChangesAsync();
    }

    private async Task<(Project Project, Employee Manager, Employee Member)> ArrangeAsync()
    {
        Employee manager = await _data.AddEmployeeAsync();
        Employee member = await _data.AddEmployeeAsync();
        Project project = await AddProjectAsync(manager.Id);
        await AssignAsync(project.Id, member.Id, new DateOnly(2020, 1, 1));
        return (project, manager, member);
    }

    private async Task<TaskDetails> CreateTaskAsync(Guid projectId, Guid? assignee, string title = "Task", DateOnly? due = null)
    {
        await using var db = NewContext();
        return await Service(db).CreateAsync(new CreateTaskCommand(projectId, title, null, assignee, due));
    }

    private async Task<TaskDetails> ChangeAsync(Guid taskId, WorkItemStatus status, TaskActor? actor = null, string? version = null)
    {
        await using var db = NewContext();
        return await Service(db).ChangeStatusAsync(taskId, status, actor ?? Admin, version);
    }

    [Fact]
    public async Task Create_WithMemberAssignee_Succeeds()
    {
        var (project, _, member) = await ArrangeAsync();

        TaskDetails task = await CreateTaskAsync(project.Id, member.Id, " Write docs ");

        task.Title.Should().Be("Write docs");
        task.Status.Should().Be(WorkItemStatus.Todo);
        task.AssigneeId.Should().Be(member.Id);
    }

    [Fact]
    public async Task Create_WithNonMemberAssignee_IsRejected()
    {
        var (project, _, _) = await ArrangeAsync();
        Employee outsider = await _data.AddEmployeeAsync();

        Func<Task> act = () => CreateTaskAsync(project.Id, outsider.Id);

        await act.Should().ThrowAsync<ProjectAssignmentRequiredException>();
    }

    [Fact]
    public async Task Create_WithExpiredOrFutureMembership_IsRejected()
    {
        var (project, _, _) = await ArrangeAsync();
        Employee past = await _data.AddEmployeeAsync();
        Employee future = await _data.AddEmployeeAsync();
        await AssignAsync(project.Id, past.Id, new DateOnly(2020, 1, 1), new DateOnly(2020, 12, 31));
        await AssignAsync(project.Id, future.Id, new DateOnly(2999, 1, 1));

        await ((Func<Task>)(() => CreateTaskAsync(project.Id, past.Id))).Should().ThrowAsync<ProjectAssignmentRequiredException>();
        await ((Func<Task>)(() => CreateTaskAsync(project.Id, future.Id))).Should().ThrowAsync<ProjectAssignmentRequiredException>();
    }

    [Fact]
    public async Task Create_WithBlankTitleOrUnknownProject_IsRejected()
    {
        var (project, _, _) = await ArrangeAsync();

        await ((Func<Task>)(() => CreateTaskAsync(project.Id, null, "  "))).Should().ThrowAsync<InvalidTaskException>();
        await ((Func<Task>)(() => CreateTaskAsync(Guid.NewGuid(), null))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Reassign_ToNonMember_IsRejected_AndToMemberSucceeds()
    {
        var (project, _, member) = await ArrangeAsync();
        Employee other = await _data.AddEmployeeAsync();
        await AssignAsync(project.Id, other.Id, new DateOnly(2020, 1, 1));
        Employee outsider = await _data.AddEmployeeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);

        await using var db = NewContext();
        await ((Func<Task>)(() => Service(db).AssignAsync(task.Id, outsider.Id, null))).Should().ThrowAsync<ProjectAssignmentRequiredException>();
        TaskDetails moved = await Service(db).AssignAsync(task.Id, other.Id, null);

        moved.AssigneeId.Should().Be(other.Id);
    }

    [Fact]
    public async Task Status_FollowsWorkflow_AndRejectsInvalidTransitions()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);

        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.Done))).Should().ThrowAsync<InvalidTaskTransitionException>();
        (await ChangeAsync(task.Id, WorkItemStatus.InProgress)).Status.Should().Be(WorkItemStatus.InProgress);
        (await ChangeAsync(task.Id, WorkItemStatus.Blocked)).Status.Should().Be(WorkItemStatus.Blocked);
        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.Done))).Should().ThrowAsync<InvalidTaskTransitionException>();
        await ChangeAsync(task.Id, WorkItemStatus.InProgress);
        (await ChangeAsync(task.Id, WorkItemStatus.Done)).Status.Should().Be(WorkItemStatus.Done);
        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.InProgress))).Should().ThrowAsync<InvalidTaskTransitionException>();
    }

    [Fact]
    public async Task Status_RequiresAnAssignee()
    {
        var (project, _, _) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, null);

        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.InProgress))).Should().ThrowAsync<InvalidTaskTransitionException>();
    }

    [Fact]
    public async Task Status_OnlyAssigneeOrManagerMayChange()
    {
        var (project, manager, member) = await ArrangeAsync();
        Employee stranger = await _data.AddEmployeeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);

        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.InProgress, new TaskActor(stranger.Id, false))))
            .Should().ThrowAsync<UnauthorizedAccessException>();
        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.InProgress, new TaskActor(null, false))))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        (await ChangeAsync(task.Id, WorkItemStatus.InProgress, new TaskActor(member.Id, false))).Status
            .Should().Be(WorkItemStatus.InProgress);
        (await ChangeAsync(task.Id, WorkItemStatus.Blocked, new TaskActor(manager.Id, false))).Status
            .Should().Be(WorkItemStatus.Blocked);
        (await ChangeAsync(task.Id, WorkItemStatus.InProgress, new TaskActor(stranger.Id, true))).Status
            .Should().Be(WorkItemStatus.InProgress);
    }

    [Fact]
    public async Task Update_WithStaleVersion_ThrowsMismatch_AndFreshVersionSucceeds()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);
        await ChangeAsync(task.Id, WorkItemStatus.InProgress);

        await using var db = NewContext();
        var command = new UpdateTaskCommand("Renamed", null, new DateOnly(2030, 1, 1), false, 5m);
        await ((Func<Task>)(() => Service(db).UpdateAsync(task.Id, command, task.Version)))
            .Should().ThrowAsync<TaskVersionMismatchException>();

        TaskDetails current = await Service(db).GetAsync(task.Id);
        TaskDetails updated = await Service(db).UpdateAsync(task.Id, command, current.Version);

        updated.Title.Should().Be("Renamed");
        updated.DueDate.Should().Be(new DateOnly(2030, 1, 1));
        updated.EstimatedHours.Should().Be(5m);
        updated.Version.Should().NotBe(current.Version);
    }

    [Fact]
    public async Task TwoSimultaneousStatusChanges_ExactlyOneWins()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);
        await ChangeAsync(task.Id, WorkItemStatus.InProgress);

        using var gate = new Barrier(2);
        Task<Exception?> Race(WorkItemStatus target) => Task.Run(async () =>
        {
            try
            {
                await using var db = NewContext();
                gate.SignalAndWait();
                await Service(db).ChangeStatusAsync(task.Id, target, Admin, null);
                return (Exception?)null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        });

        Exception?[] results = await Task.WhenAll(Race(WorkItemStatus.Done), Race(WorkItemStatus.Blocked));

        // Both targets are valid from InProgress, but neither is valid from the other's result, so the loser is rejected.
        results.Count(r => r is null).Should().Be(1);
        results.Single(r => r is not null).Should().BeOfType<InvalidTaskTransitionException>();
        await using var check = NewContext();
        TaskDetails final = await Service(check).GetAsync(task.Id);
        final.Status.Should().BeOneOf(WorkItemStatus.Done, WorkItemStatus.Blocked);
    }

    [Fact]
    public async Task TwoSimultaneousSameStatusChanges_WithSameVersion_OneMismatches()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);

        using var gate = new Barrier(2);
        Task<Exception?> Race() => Task.Run(async () =>
        {
            try
            {
                await using var db = NewContext();
                gate.SignalAndWait();
                await Service(db).ChangeStatusAsync(task.Id, WorkItemStatus.InProgress, Admin, task.Version);
                return (Exception?)null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        });

        Exception?[] results = await Task.WhenAll(Race(), Race());

        results.Count(r => r is null).Should().Be(1);
        results.Single(r => r is not null).Should().BeOfType<TaskVersionMismatchException>();
    }

    [Fact]
    public async Task Search_FiltersPagesAndSorts()
    {
        var (project, _, member) = await ArrangeAsync();
        var (otherProject, _, _) = await ArrangeAsync();
        for (int i = 1; i <= 5; i++)
        {
            await CreateTaskAsync(project.Id, i % 2 == 0 ? member.Id : null, $"Alpha {i}", new DateOnly(2030, 1, i));
        }
        await CreateTaskAsync(project.Id, null, "Beta report");
        await CreateTaskAsync(otherProject.Id, null, "Elsewhere");

        await using var db = NewContext();
        TaskService service = Service(db);

        PagedResult<TaskDetails> page1 = await service.SearchAsync(new TaskQuery(ProjectId: project.Id), 1, 4);
        PagedResult<TaskDetails> page2 = await service.SearchAsync(new TaskQuery(ProjectId: project.Id), 2, 4);
        page1.TotalCount.Should().Be(6);
        page1.Items.Select(t => t.Title).Should().Equal("Alpha 1", "Alpha 2", "Alpha 3", "Alpha 4");
        page2.Items.Select(t => t.Title).Should().Equal("Alpha 5", "Beta report");

        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, AssigneeId: member.Id), 1, 10)).TotalCount.Should().Be(2);
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, DueBefore: new DateOnly(2030, 1, 3)), 1, 10)).TotalCount.Should().Be(2);
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, Search: "BETA"), 1, 10)).Items.Should().ContainSingle();
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, Status: WorkItemStatus.Done), 1, 10)).TotalCount.Should().Be(0);

        PagedResult<TaskDetails> byTitleDesc = await service.SearchAsync(
            new TaskQuery(ProjectId: project.Id, SortBy: TaskSortField.Title, Descending: true), 1, 2);
        byTitleDesc.Items.Select(t => t.Title).Should().Equal("Beta report", "Alpha 5");

        await ((Func<Task>)(() => service.SearchAsync(new TaskQuery(), 0, 10))).Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task OverdueAndBoard_ReflectDueDatesAndStatuses()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails late = await CreateTaskAsync(project.Id, member.Id, "Late", new DateOnly(2021, 1, 1));
        TaskDetails lateDone = await CreateTaskAsync(project.Id, member.Id, "Late done", new DateOnly(2021, 1, 1));
        await CreateTaskAsync(project.Id, null, "Future", new DateOnly(2999, 1, 1));
        await CreateTaskAsync(project.Id, null, "No date");
        await ChangeAsync(lateDone.Id, WorkItemStatus.InProgress);
        await ChangeAsync(lateDone.Id, WorkItemStatus.Done);

        await using var db = NewContext();
        PagedResult<TaskDetails> overdue = await Service(db).SearchAsync(new TaskQuery(OverdueOnly: true), 1, 10);
        overdue.Items.Should().ContainSingle().Which.Id.Should().Be(late.Id);
        overdue.Items[0].IsOverdue.Should().BeTrue();

        ProjectTaskBoard board = await Service(db).GetBoardAsync(project.Id);
        board.Total.Should().Be(4);
        board.Overdue.Should().Be(1);
        board.Unassigned.Should().Be(2);
        board.ByStatus.Single(c => c.Status == WorkItemStatus.Todo).Count.Should().Be(3);
        board.ByStatus.Single(c => c.Status == WorkItemStatus.Done).Count.Should().Be(1);
        board.ByStatus.Single(c => c.Status == WorkItemStatus.Blocked).Count.Should().Be(0);
    }

    [Fact]
    public async Task Workflow_IncludesInReviewAndCancelled()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails reviewed = await CreateTaskAsync(project.Id, member.Id, "Reviewed");
        await ChangeAsync(reviewed.Id, WorkItemStatus.InProgress);
        (await ChangeAsync(reviewed.Id, WorkItemStatus.InReview)).Status.Should().Be(WorkItemStatus.InReview);
        await ((Func<Task>)(() => ChangeAsync(reviewed.Id, WorkItemStatus.Blocked))).Should().ThrowAsync<InvalidTaskTransitionException>();
        await ChangeAsync(reviewed.Id, WorkItemStatus.InProgress);
        await ChangeAsync(reviewed.Id, WorkItemStatus.InReview);
        TaskDetails done = await ChangeAsync(reviewed.Id, WorkItemStatus.Done);
        done.ProgressPercent.Should().Be(100);
        await ((Func<Task>)(() => ChangeAsync(reviewed.Id, WorkItemStatus.Cancelled))).Should().ThrowAsync<InvalidTaskTransitionException>();

        TaskDetails unassigned = await CreateTaskAsync(project.Id, null, "Drop me", new DateOnly(2021, 1, 1));
        (await ChangeAsync(unassigned.Id, WorkItemStatus.Cancelled)).Status.Should().Be(WorkItemStatus.Cancelled);
        await ((Func<Task>)(() => ChangeAsync(unassigned.Id, WorkItemStatus.InProgress))).Should().ThrowAsync<InvalidTaskTransitionException>();

        await using var db = NewContext();
        await ((Func<Task>)(() => Service(db).UpdateAsync(unassigned.Id, new UpdateTaskCommand("x", null, null, false, null), null)))
            .Should().ThrowAsync<InvalidTaskTransitionException>();
        (await Service(db).SearchAsync(new TaskQuery(OverdueOnly: true), 1, 10)).TotalCount.Should().Be(0);
        (await Service(db).GetBoardAsync(project.Id)).ByStatus.Single(c => c.Status == WorkItemStatus.Cancelled).Count.Should().Be(1);
    }

    [Fact]
    public async Task PriorityAndProgress_AreStoredFilteredAndSorted()
    {
        var (project, _, member) = await ArrangeAsync();
        await using (var db = NewContext())
        {
            foreach ((string title, TaskPriority p) in new[] { ("a", TaskPriority.Low), ("b", TaskPriority.Critical), ("c", TaskPriority.High), ("d", TaskPriority.Medium) })
            {
                await Service(db).CreateAsync(new CreateTaskCommand(project.Id, title, null, null, null, 0m, p));
            }
        }

        await using var read = NewContext();
        TaskService service = Service(read);
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, SortBy: TaskSortField.Priority, Descending: true), 1, 10))
            .Items.Select(t => t.Title).Should().Equal("b", "c", "d", "a");
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, SortBy: TaskSortField.Priority), 1, 10))
            .Items.Select(t => t.Title).Should().Equal("a", "d", "c", "b");
        (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, Priority: TaskPriority.High), 1, 10))
            .Items.Should().ContainSingle().Which.Title.Should().Be("c");

        TaskDetails task = (await service.SearchAsync(new TaskQuery(ProjectId: project.Id, Priority: TaskPriority.Low), 1, 10)).Items[0];
        TaskDetails updated = await service.UpdateAsync(task.Id, new UpdateTaskCommand(null, null, null, false, null, TaskPriority.High, 40), task.Version);
        updated.Priority.Should().Be(TaskPriority.High);
        updated.ProgressPercent.Should().Be(40);
        await ((Func<Task>)(() => service.UpdateAsync(task.Id, new UpdateTaskCommand(null, null, null, false, null, null, 101), null)))
            .Should().ThrowAsync<InvalidTaskException>();
    }

    [Fact]
    public async Task EveryChange_WritesActivityRows_AndVersionAdvances()
    {
        var (project, manager, member) = await ArrangeAsync();
        Employee other = await _data.AddEmployeeAsync();
        await AssignAsync(project.Id, other.Id, new DateOnly(2020, 1, 1));
        await using var db = NewContext();
        TaskService service = Service(db);

        TaskDetails task = await service.CreateAsync(new CreateTaskCommand(project.Id, "T", null, member.Id, null, 0m, TaskPriority.Low, manager.Id));
        TaskDetails assigned = await service.AssignAsync(task.Id, other.Id, task.Version, manager.Id);
        assigned.Version.Should().NotBe(task.Version);
        TaskDetails edited = await service.UpdateAsync(task.Id, new UpdateTaskCommand("T2", null, null, false, 3m, TaskPriority.High, 10, manager.Id), assigned.Version);
        await service.ChangeStatusAsync(task.Id, WorkItemStatus.InProgress, new TaskActor(other.Id, false), edited.Version);
        await service.AddCommentAsync(task.Id, other.Id, "  looks good ");

        PagedResult<TaskActivityDetails> activity = await service.ListActivityAsync(task.Id, 1, 50);
        activity.Items.Select(a => a.Action).Should().BeEquivalentTo(new[]
        {
            "Created", "Reassigned", "TitleChanged", "EstimateChanged", "PriorityChanged", "ProgressChanged", "StatusChanged", "CommentAdded",
        });
        activity.Items.Single(a => a.Action == "StatusChanged").Should().Match<TaskActivityDetails>(
            a => a.OldValue == "Todo" && a.NewValue == "InProgress" && a.ActorId == other.Id);

        PagedResult<TaskCommentDetails> comments = await service.ListCommentsAsync(task.Id, 1, 10);
        comments.Items.Should().ContainSingle().Which.Body.Should().Be("looks good");
        await ((Func<Task>)(() => service.AddCommentAsync(task.Id, other.Id, "  "))).Should().ThrowAsync<InvalidTaskException>();
        await ((Func<Task>)(() => service.AddCommentAsync(Guid.NewGuid(), other.Id, "x"))).Should().ThrowAsync<EntityNotFoundException>();
        await ((Func<Task>)(() => service.ListActivityAsync(Guid.NewGuid(), 1, 10))).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task FailedChange_WritesNoActivity()
    {
        var (project, _, member) = await ArrangeAsync();
        TaskDetails task = await CreateTaskAsync(project.Id, member.Id);

        await ((Func<Task>)(() => ChangeAsync(task.Id, WorkItemStatus.Done))).Should().ThrowAsync<InvalidTaskTransitionException>();

        await using var db = NewContext();
        (await Service(db).ListActivityAsync(task.Id, 1, 10)).Items.Should().ContainSingle().Which.Action.Should().Be("Created");
    }
}
