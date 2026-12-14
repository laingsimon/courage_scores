param()
$OxfmtCommentHeading = "npm oxfmt report"
$BypassNpmOxfmtViaCommentContent = "bypass npm oxfmt"
$GitHubMarkdownCodeBlock="``````"

Import-Module -Name "$PSScriptRoot/NpmFunctions.psm1"
Import-Module -Name "$PSScriptRoot/GitHubFunctions.psm1"

Function Write-Message($Message)
{
    [Console]::Out.WriteLine($Message)
}

$RefName=$env:GITHUB_REF_NAME # will be in the format <pr_number>/merge
$Token=$env:GITHUB_TOKEN
If ($RefName -ne $null)
{
    $PullRequestNumber=$RefName.Replace("/merge", "")
}
else
{
    $PullRequestNumber = ""
}
$Repo = $env:GITHUB_REPOSITORY
$GitHubEvent = $env:GITHUB_EVENT_NAME

if ($GitHubEvent -ne "pull_request")
{
    if ($PullRequestNumber -eq "main" -and $GitHubEvent -eq "push")
    {
        # find the pull request for main
        $PullRequest = Get-PullRequests -GitHubToken $Token -Repo $Repo -Base "release"
        if ($PullRequest -ne $null)
        {
            $PullRequestNumber = "$($PullRequest.number)"
            $GitHubEvent = "pull_request"
        }
        else
        {
            Write-Host "Unable to find pull-request to release, unable to add npm oxfmt comments"
        }
    }
    else
    {
        Write-Host "Not a push to main, unable to add npm oxfmt comments"
    }
}

if ($GitHubEvent -eq "pull_request")
{
    $CommentsUrl = "https://api.github.com/repos/$($Repo)/issues/$($PullRequestNumber)/comments"
    $OxfmtComments = [array] (Get-PullRequestComments -GitHubToken $Token -Repo $Repo -CommentsUrl $CommentsUrl -CommentHeading $OxfmtCommentHeading)
    $BypassNpmOxfmtComments = [array] (Get-PullRequestComments -GitHubToken $Token -Repo $Repo -CommentsUrl $CommentsUrl -CommentHeading $BypassNpmOxfmtViaCommentContent -ExactMatch)
    $OutdatedComments = [array] (Get-PullRequestComments -GitHubToken $Token -Repo $Repo -CommentsUrl $CommentsUrl -CommentHeading $OutdatedCommentHeading)
}

Write-Message "Running Oxfmt..."
$null = Invoke-NpmCommand -Command "install"

$OxfmtCheckResult = Invoke-NpxCommand -Command "oxfmt --check"
Write-Message "oxfmt --check exit code: $($OxfmtCheckResult.ExitCode)"

If ($OxfmtCheckResult.ExitCode -ne 0)
{
    Write-Message "oxfmt --check stdout:"
    Write-Message $OxfmtCheckResult.output
    Write-Message "oxfmt --check stderr:"
    Write-Message $OxfmtCheckResult.error

    $OxfmtWriteResult = Invoke-NpxCommand -Command "oxfmt"
    Write-Message "oxfmt exit code: $($OxfmtWriteResult.ExitCode)"
    Write-Message "oxfmt stderr:"
    Write-Message $OxfmtWriteResult.error
    $GitDiffContent = (git diff) -join "`n"

    $BypassInstruction="Add comment to this PR with the content **$($BypassNpmOxfmtViaCommentContent)** to bypass these checks when the workflow runs next"
    if ($BypassNpmOxfmtComments.Length -gt 0)
    {
        $BypassInstruction="A comment exists with the wording **$($BypassNpmOxfmtViaCommentContent)**; warnings are ignored for this PR"
    }

    $CommentContent = "$($OxfmtCheckResult.output)`n$($OxfmtCheckResult.error)`n$($GitDiffContent)"

    if ($GitHubEvent -eq "pull_request")
    {
        Update-PullRequestComment -GitHubToken $Token -Repo $Repo -PullRequestNumber $PullRequestNumber -Comments $OxfmtComments -Markdown "#### $($OxfmtCommentHeading)`n`n$($GitHubMarkdownCodeBlock)`n$($CommentContent)`n$($GitHubMarkdownCodeBlock)`n$($BypassInstruction)"
    }
    else
    {
        Write-Host "#### $($OxfmtCommentHeading)`n`n$($GitHubMarkdownCodeBlock)`n$($CommentContent)`n$($GitHubMarkdownCodeBlock)`n$($BypassInstruction)"
    }

    If ($BypassNpmOxfmtComments.Length -gt 0)
    {
        Write-Message "npm oxfmt warnings have been bypassed by request"
        Exit 0
    }

    Exit -1
}

Remove-ExistingComments -GitHubToken $Token -Comments $OxfmtComments
