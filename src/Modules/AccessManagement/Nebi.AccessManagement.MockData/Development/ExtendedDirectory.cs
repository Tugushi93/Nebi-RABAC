using Nebi.AccessManagement.MockData.Domain.Entities;

namespace Nebi.AccessManagement.MockData.Development;

/// <summary>
/// The people and organizations of the <see cref="SeedProfile.Extended"/> development dataset,
/// shared by the platform seed (which owns users, organizations and memberships) and by every
/// product's extended seed (which places those people into its own groups).
/// </summary>
/// <remarks>
/// <para>
/// Everything here is fictional and deterministic: names come from fixed pools, identifiers are
/// derived from names (<c>user-&lt;first&gt;-&lt;last&gt;</c>), membership identifiers from the user
/// and organization (<see cref="MembershipId"/>). There is no clock and no random source, so two
/// compositions are identical and an application restart reproduces the same configuration.
/// </para>
/// <para>
/// The Minimal seed's people (user-keti, user-nino, … user-platform) are not repeated here; the
/// extended seed only adds. Existing identifiers are never redefined.
/// </para>
/// </remarks>
public static class ExtendedDirectory
{
    // ---- organizations ------------------------------------------------------------------------

    /// <summary>Nebi Georgia (Minimal seed): HR, Tikito, Chat, CRM.</summary>
    public const string OrgA = "org-a";

    /// <summary>Nebi Europe (Minimal seed): HR, Tikito, CRM.</summary>
    public const string OrgB = "org-b";

    /// <summary>
    /// Nebi Archive (Minimal seed, <b>disabled</b>). The extended dataset keeps retained HR and
    /// Tikito configuration under it, which is the "disabled organization with previously active
    /// subscriptions" case.
    /// </summary>
    public const string OrgArchive = "org-c";

    /// <summary>Nebi Armenia: HR, Chat; CRM previously active, now disabled; no Tikito subscription.</summary>
    public const string OrgArmenia = "org-am";

    /// <summary>Nebi Azerbaijan: Tikito, Chat, CRM; HR previously active, now disabled.</summary>
    public const string OrgAzerbaijan = "org-az";

    /// <summary>Nebi Turkey: HR, Tikito, Chat, CRM.</summary>
    public const string OrgTurkey = "org-tr";

    public static IReadOnlyList<Organization> AdditionalOrganizations =>
    [
        new Organization(OrgArmenia, "Nebi Armenia", EntityStatus.Active),
        new Organization(OrgAzerbaijan, "Nebi Azerbaijan", EntityStatus.Active),
        new Organization(OrgTurkey, "Nebi Turkey", EntityStatus.Active)
    ];

    /// <summary>Every organization of the Extended profile, Minimal ones included.</summary>
    public static IReadOnlyList<string> AllOrganizations => [OrgA, OrgB, OrgArchive, OrgArmenia, OrgAzerbaijan, OrgTurkey];

    // ---- named people -------------------------------------------------------------------------
    //
    // Representative users (requirement 19) and the administrators and managers the product seeds
    // build their configuration around. Each constant is a stable identifier.

    /// <summary>Scenario A: HR Finance manager, Tikito operator of brand-a-1 and brand-a-2, Chat sender, CRM reader (org-a).</summary>
    public const string ScenarioA = "user-elene-japaridze";

    /// <summary>Scenario B: HR administrator in org-a, ordinary HR employee (Self reach) in org-b.</summary>
    public const string ScenarioB = "user-irakli-maisuradze";

    /// <summary>Scenario C: Tikito brand operator in org-a, CRM administrator in org-b.</summary>
    public const string ScenarioC = "user-sopho-tsereteli";

    /// <summary>Scenario D: HR read Finance + update Engineering; Tikito read brand-a-1 + close brand-a-2 (org-a).</summary>
    public const string ScenarioD = "user-nika-gelovani";

    /// <summary>Scenario E: active member of org-a in no group at all.</summary>
    public const string ScenarioE = "user-teona-khutsishvili";

    /// <summary>Scenario F: disabled account with retained HR configuration in org-a.</summary>
    public const string ScenarioF = "user-badri-lomtadze";

    /// <summary>Scenario G: active membership of org-a, disabled membership of org-b, configuration in both.</summary>
    public const string ScenarioG = "user-lika-chanturia";

    /// <summary>Scenario H: crm.customer.read through two independent assignments in org-a.</summary>
    public const string ScenarioH = "user-otar-gigauri";

    // Organization Administrators of the new organizations (appointed through the access product).
    public const string AdminArmenia = "user-armen-sargsyan";
    public const string AdminAzerbaijan = "user-leyla-mammadova";
    public const string AdminTurkey = "user-emre-yilmaz";
    public const string AdminArchive = "user-zaza-chkhaidze";

    // HR, org-a.
    public const string HrAdministratorA = "user-natia-beridze";           // HR Manager + EveryoneInOrganization
    public const string FinanceManagerA = "user-davit-kapanadze";          // Finance Approver over dg-a-finance
    public const string EngineeringManagerA = "user-tornike-okruashvili";  // Engineering Team Lead over the Engineering subtree
    public const string DualUnitManagerA = "user-manana-tsiklauri";        // Finance Approver over Finance and Engineering
    public const string ExplicitApproverA = "user-goga-nadiradze";         // Finance Approver over one named employee
    public const string PayrollViewerA = "user-eka-sharashidze";
    public const string RecruitmentManagerA = "user-shota-abesadze";
    public const string ReportingSpecialistA = "user-tinatin-gabunia";
    public const string SupportTeamLeadA = "user-nino-tsintsadze";         // direct unit only (Customer Support)
    public const string SelfServiceEmployeeA = "user-giorgi-darchia";      // HR Viewer with Self only

    // Tikito, org-a.
    public const string TikitoAdministratorA = "user-lasha-kobakhidze";
    public const string TikitoOperatorOneBrandA = "user-ani-dolidze";      // brand-a-1 only
    public const string TikitoOperatorManyBrandsA = "user-mate-tabatadze"; // three brands
    public const string TikitoViewerA = "user-salome-gigolashvili";        // AllBrandsOfOrganization, read only
    public const string TikitoNoScopeA = "user-beka-kiknadze";             // configured brand permissions, no scope row
    public const string TikitoCreateOnlyA = "user-keti-gvazava";           // create for selected brands
    public const string TikitoDeleteOnlyA = "user-rati-mikeladze";         // delete for one brand, read for another

    // Chat, org-a.
    public const string ChatModeratorA = "user-tamta-javakhishvili";
    public const string ChatReadOnlyA = "user-luka-pataridze";

    // CRM, org-a.
    public const string CrmViewerA = "user-maia-kldiashvili";

    // org-b.
    public const string TikitoOperatorB = "user-pierre-dubois";
    public const string TikitoViewerB = "user-anna-schmidt";
    public const string HrFinanceManagerB = "user-marco-rossi";
    public const string HrEngineeringManagerB = "user-ingrid-larsen";
    public const string CrmOperatorB = "user-tomas-novak";

    // org-am.
    public const string HrAdministratorArmenia = "user-anahit-avetisyan";
    public const string HrFinanceManagerArmenia = "user-vahan-mkrtchyan";
    public const string ChatModeratorArmenia = "user-ani-petrosyan";
    public const string ChatSenderArmenia = "user-hayk-grigoryan";
    public const string ChatReadOnlyArmenia = "user-lilit-hakobyan";

    // org-az.
    public const string TikitoAdministratorAzerbaijan = "user-rashad-aliyev";
    public const string TikitoOperatorAzerbaijan = "user-nigar-huseynova";       // AllBrandsOfOrganization
    public const string TikitoAssignmentManagerAzerbaijan = "user-tural-hasanov";
    public const string TikitoClosureOperatorAzerbaijan = "user-aysel-guliyeva";
    public const string CrmAdministratorAzerbaijan = "user-kamran-ismayilov";
    public const string CrmOperatorAzerbaijan = "user-gunel-rzayeva";
    public const string ChatSenderAzerbaijan = "user-elvin-mammadov";

    // org-tr.
    public const string HrAdministratorTurkey = "user-selin-kaya";
    public const string HrFinanceManagerTurkey = "user-mehmet-celik";          // also CRM administrator
    public const string HrEngineeringManagerTurkey = "user-ayse-demir";
    public const string TikitoOperatorTurkey = "user-burak-demir";
    public const string TikitoReviewerTurkey = "user-zeynep-arslan";
    public const string TikitoSupervisorTurkey = "user-cem-yildiz";
    public const string ChatModeratorTurkey = "user-deniz-sahin";
    public const string CrmViewerTurkey = "user-elif-ozturk";
    public const string CrmOperatorTurkey = "user-can-aydin";

    // org-c (disabled organization, retained configuration).
    public const string HrManagerArchive = "user-nukri-metreveli";
    public const string TikitoOperatorArchive = "user-eteri-japaridze";

    /// <summary>A named person of the extended dataset and the memberships they hold.</summary>
    public sealed record Person(
        string UserId,
        string DisplayName,
        EntityStatus Status,
        IReadOnlyList<(string OrganizationId, EntityStatus Status)> Memberships,
        string Purpose);

    private static (string, EntityStatus) In(string organizationId, bool active = true)
        => (organizationId, active ? EntityStatus.Active : EntityStatus.Disabled);

    public static IReadOnlyList<Person> Named { get; } =
    [
        new(ScenarioA, "Elene Japaridze", EntityStatus.Active, [In(OrgA)], "Scenario A: four products in one organization"),
        new(ScenarioB, "Irakli Maisuradze", EntityStatus.Active, [In(OrgA), In(OrgB)], "Scenario B: HR administrator in A, HR employee in B"),
        new(ScenarioC, "Sopho Tsereteli", EntityStatus.Active, [In(OrgA), In(OrgB)], "Scenario C: Tikito operator in A, CRM administrator in B"),
        new(ScenarioD, "Nika Gelovani", EntityStatus.Active, [In(OrgA)], "Scenario D: different reaches per key in HR and Tikito"),
        new(ScenarioE, "Teona Khutsishvili", EntityStatus.Active, [In(OrgA)], "Scenario E: member without groups or permissions"),
        new(ScenarioF, "Badri Lomtadze", EntityStatus.Disabled, [In(OrgA)], "Scenario F: disabled account with retained assignments"),
        new(ScenarioG, "Lika Chanturia", EntityStatus.Active, [In(OrgA), In(OrgB, active: false)], "Scenario G: active in A, disabled membership in B"),
        new(ScenarioH, "Otar Gigauri", EntityStatus.Active, [In(OrgA)], "Scenario H: one key through two independent assignments"),

        new(AdminArmenia, "Armen Sargsyan", EntityStatus.Active, [In(OrgArmenia)], "Organization Administrator, Nebi Armenia"),
        new(AdminAzerbaijan, "Leyla Mammadova", EntityStatus.Active, [In(OrgAzerbaijan)], "Organization Administrator, Nebi Azerbaijan"),
        new(AdminTurkey, "Emre Yilmaz", EntityStatus.Active, [In(OrgTurkey)], "Organization Administrator, Nebi Turkey"),
        new(AdminArchive, "Zaza Chkhaidze", EntityStatus.Active, [In(OrgArchive)], "Organization Administrator, Nebi Archive (disabled organization)"),

        new(HrAdministratorA, "Natia Beridze", EntityStatus.Active, [In(OrgA)], "HR administrator: HR Manager over everyone in org-a"),
        new(FinanceManagerA, "Davit Kapanadze", EntityStatus.Active, [In(OrgA)], "Manager A: Finance Approver over Finance"),
        new(EngineeringManagerA, "Tornike Okruashvili", EntityStatus.Active, [In(OrgA)], "Manager B: Engineering Team Lead over the Engineering subtree"),
        new(DualUnitManagerA, "Manana Tsiklauri", EntityStatus.Active, [In(OrgA)], "Manager C: Finance Approver over Finance and Engineering"),
        new(ExplicitApproverA, "Goga Nadiradze", EntityStatus.Active, [In(OrgA)], "Approver D: Finance Approver over one named employee"),
        new(PayrollViewerA, "Eka Sharashidze", EntityStatus.Active, [In(OrgA)], "Payroll Viewer over Payroll"),
        new(RecruitmentManagerA, "Shota Abesadze", EntityStatus.Active, [In(OrgA)], "Recruitment Manager over Human Resources subtree"),
        new(ReportingSpecialistA, "Tinatin Gabunia", EntityStatus.Active, [In(OrgA)], "HR Reporting Specialist: report over everyone, brand report over brand-a-1"),
        new(SupportTeamLeadA, "Nino Tsintsadze", EntityStatus.Active, [In(OrgA)], "Team leader: Customer Support unit only, descendants excluded"),
        new(SelfServiceEmployeeA, "Giorgi Darchia", EntityStatus.Active, [In(OrgA)], "Employee with Self reach only"),

        new(TikitoAdministratorA, "Lasha Kobakhidze", EntityStatus.Active, [In(OrgA)], "Tikito Administrator over every brand of org-a"),
        new(TikitoOperatorOneBrandA, "Ani Dolidze", EntityStatus.Active, [In(OrgA)], "Tikito Operator over brand-a-1 only"),
        new(TikitoOperatorManyBrandsA, "Mate Tabatadze", EntityStatus.Active, [In(OrgA)], "Tikito Operator over three named brands"),
        new(TikitoViewerA, "Salome Gigolashvili", EntityStatus.Active, [In(OrgA)], "Tikito Viewer over all brands (explicit wildcard)"),
        new(TikitoNoScopeA, "Beka Kiknadze", EntityStatus.Active, [In(OrgA)], "Tikito Operator role with no scope row"),
        new(TikitoCreateOnlyA, "Keti Gvazava", EntityStatus.Active, [In(OrgA)], "Create tickets for selected brands only"),
        new(TikitoDeleteOnlyA, "Rati Mikeladze", EntityStatus.Active, [In(OrgA)], "Delete for one brand, read for another (critical same-assignment case)"),

        new(ChatModeratorA, "Tamta Javakhishvili", EntityStatus.Active, [In(OrgA)], "Chat Moderator (read and send)"),
        new(ChatReadOnlyA, "Luka Pataridze", EntityStatus.Active, [In(OrgA)], "Read-only Chat User"),
        new(CrmViewerA, "Maia Kldiashvili", EntityStatus.Active, [In(OrgA)], "Customer Viewer"),

        new(TikitoOperatorB, "Pierre Dubois", EntityStatus.Active, [In(OrgB)], "Tikito Operator over brand-b-1 and brand-b-2"),
        new(TikitoViewerB, "Anna Schmidt", EntityStatus.Active, [In(OrgB)], "Tikito Viewer over all brands of org-b"),
        new(HrFinanceManagerB, "Marco Rossi", EntityStatus.Active, [In(OrgB)], "HR Finance manager, org-b"),
        new(HrEngineeringManagerB, "Ingrid Larsen", EntityStatus.Active, [In(OrgB)], "HR Engineering manager, org-b"),
        new(CrmOperatorB, "Tomas Novak", EntityStatus.Active, [In(OrgB)], "CRM Operator, org-b"),

        new(HrAdministratorArmenia, "Anahit Avetisyan", EntityStatus.Active, [In(OrgArmenia)], "HR administrator, Nebi Armenia"),
        new(HrFinanceManagerArmenia, "Vahan Mkrtchyan", EntityStatus.Active, [In(OrgArmenia)], "Finance Approver, Nebi Armenia"),
        new(ChatModeratorArmenia, "Ani Petrosyan", EntityStatus.Active, [In(OrgArmenia)], "Chat Moderator, Nebi Armenia"),
        new(ChatSenderArmenia, "Hayk Grigoryan", EntityStatus.Active, [In(OrgArmenia)], "Message Sender, Nebi Armenia"),
        new(ChatReadOnlyArmenia, "Lilit Hakobyan", EntityStatus.Active, [In(OrgArmenia)], "Read-only Chat User, Nebi Armenia"),

        new(TikitoAdministratorAzerbaijan, "Rashad Aliyev", EntityStatus.Active, [In(OrgAzerbaijan)], "Tikito Administrator, Nebi Azerbaijan"),
        new(TikitoOperatorAzerbaijan, "Nigar Huseynova", EntityStatus.Active, [In(OrgAzerbaijan)], "Brand Operator over all brands, Nebi Azerbaijan"),
        new(TikitoAssignmentManagerAzerbaijan, "Tural Hasanov", EntityStatus.Active, [In(OrgAzerbaijan)], "Ticket Assignment Manager over two brands"),
        new(TikitoClosureOperatorAzerbaijan, "Aysel Guliyeva", EntityStatus.Active, [In(OrgAzerbaijan)], "Ticket Closure Operator over one brand"),
        new(CrmAdministratorAzerbaijan, "Kamran Ismayilov", EntityStatus.Active, [In(OrgAzerbaijan)], "CRM Administrator, Nebi Azerbaijan"),
        new(CrmOperatorAzerbaijan, "Gunel Rzayeva", EntityStatus.Active, [In(OrgAzerbaijan)], "CRM Operator, Nebi Azerbaijan"),
        new(ChatSenderAzerbaijan, "Elvin Mammadov", EntityStatus.Active, [In(OrgAzerbaijan)], "Message Sender, Nebi Azerbaijan"),

        new(HrAdministratorTurkey, "Selin Kaya", EntityStatus.Active, [In(OrgTurkey)], "HR administrator, Nebi Turkey"),
        new(HrFinanceManagerTurkey, "Mehmet Celik", EntityStatus.Active, [In(OrgTurkey)], "Finance Approver and CRM Administrator, Nebi Turkey"),
        new(HrEngineeringManagerTurkey, "Ayse Demir", EntityStatus.Active, [In(OrgTurkey)], "Engineering Team Lead, Nebi Turkey"),
        new(TikitoOperatorTurkey, "Burak Demir", EntityStatus.Active, [In(OrgTurkey)], "Brand Operator, Nebi Turkey"),
        new(TikitoReviewerTurkey, "Zeynep Arslan", EntityStatus.Active, [In(OrgTurkey)], "Ticket Reviewer, Nebi Turkey"),
        new(TikitoSupervisorTurkey, "Cem Yildiz", EntityStatus.Active, [In(OrgTurkey)], "Ticket Supervisor over all brands, Nebi Turkey"),
        new(ChatModeratorTurkey, "Deniz Sahin", EntityStatus.Active, [In(OrgTurkey)], "Chat Moderator, Nebi Turkey"),
        new(CrmViewerTurkey, "Elif Ozturk", EntityStatus.Active, [In(OrgTurkey)], "Customer Viewer, Nebi Turkey"),
        new(CrmOperatorTurkey, "Can Aydin", EntityStatus.Active, [In(OrgTurkey)], "Customer Operator, Nebi Turkey"),

        new(HrManagerArchive, "Nukri Metreveli", EntityStatus.Active, [In(OrgArchive)], "HR Manager retained in the disabled organization"),
        new(TikitoOperatorArchive, "Eteri Japaridze", EntityStatus.Active, [In(OrgArchive)], "Tikito Operator retained in the disabled organization")
    ];

    // ---- generated staff ---------------------------------------------------------------------
    //
    // The bulk of the dataset: employees and ordinary members without a special part to play.
    // Deterministic combinations of fixed name pools; every 13th account is disabled; some hold a
    // second membership, active or disabled, in another organization.

    private static readonly string[] GeorgianFirst = ["Aleksandre", "Anano", "Archil", "Barbare", "Besik", "Daviti", "Diana", "Elguja", "Gela", "Gvantsa", "Iason", "Ketevan", "Lado", "Lela", "Mariami", "Merab", "Natela", "Nikoloz", "Nugzar", "Otari", "Paata", "Revaz", "Sandro", "Shorena", "Temur", "Tsira", "Vakhtang", "Zviad", "Khatia", "Guram"];
    private static readonly string[] GeorgianLast = ["Abuladze", "Bakradze", "Chkhartishvili", "Dvalishvili", "Esebua", "Gagnidze", "Iashvili", "Jorbenadze", "Kalandadze", "Lezhava", "Machavariani", "Nozadze", "Oniani", "Papuashvili", "Ramishvili", "Samkharadze", "Tabidze", "Ugrekhelidze", "Vashakidze", "Zhvania", "Kutateladze", "Mamulashvili", "Gogichaishvili", "Kharaishvili"];
    private static readonly string[] EuropeanFirst = ["Lucas", "Emma", "Noah", "Sofia", "Liam", "Mila", "Hugo", "Clara", "Jonas", "Lea", "Mateo", "Ines", "Felix", "Nora", "Oscar", "Elsa", "Adam", "Julia", "Louis", "Hanna", "Viktor", "Alice", "Milan", "Greta"];
    private static readonly string[] EuropeanLast = ["Bauer", "Moreau", "Fischer", "Bianchi", "Janssen", "Kowalski", "Nielsen", "Petit", "Ricci", "Schneider", "Vermeer", "Weber", "Costa", "Lindqvist", "Horvath", "Dimitrov"];
    private static readonly string[] ArmenianFirst = ["Aram", "Gayane", "Tigran", "Narine", "Levon", "Mariam", "Karen", "Sona", "Davit", "Lusine", "Vardan", "Arpine", "Gor", "Nune", "Ruben", "Tatev"];
    private static readonly string[] ArmenianLast = ["Hovhannisyan", "Karapetyan", "Harutyunyan", "Galstyan", "Vardanyan", "Manukyan", "Ghazaryan", "Melkonyan", "Stepanyan", "Babayan", "Simonyan", "Khachatryan"];
    private static readonly string[] AzerbaijaniFirst = ["Ali", "Aygun", "Farid", "Sabina", "Murad", "Lala", "Orkhan", "Narmin", "Samir", "Fidan", "Vusal", "Sevinj", "Ilgar", "Nargiz", "Javid", "Ulviyya"];
    private static readonly string[] AzerbaijaniLast = ["Ahmadov", "Hajiyev", "Mammadli", "Karimov", "Jafarov", "Abbasova", "Safarov", "Valiyev", "Rahimli", "Nasirov", "Quliyev", "Bayramova"];
    private static readonly string[] TurkishFirst = ["Ahmet", "Merve", "Mustafa", "Esra", "Kerem", "Buse", "Yusuf", "Derya", "Baris", "Gizem", "Onur", "Seda", "Tolga", "Pinar", "Umut", "Ebru", "Serkan", "Melis"];
    private static readonly string[] TurkishLast = ["Kaplan", "Aksoy", "Polat", "Erdogan", "Kurt", "Ozdemir", "Koc", "Sari", "Tekin", "Dogan", "Avci", "Yavuz", "Bulut", "Korkmaz"];

    /// <summary>Staff per organization, in a fixed order. Second memberships are deterministic too.</summary>
    public static IReadOnlyList<Person> Staff { get; } = BuildStaff();

    private static IReadOnlyList<Person> BuildStaff()
    {
        var people = new List<Person>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var named in Named) taken.Add(named.UserId);

        void Generate(string organizationId, string[] first, string[] last, int count, int step, string? secondOrganization, bool secondActive)
        {
            var produced = 0;
            for (var i = 0; produced < count; i++)
            {
                var firstName = first[i % first.Length];
                var lastName = last[(i * step + i / first.Length) % last.Length];
                var userId = $"user-{Slug(firstName)}-{Slug(lastName)}";
                if (!taken.Add(userId)) continue;

                var disabled = produced % 13 == 12;
                var memberships = new List<(string, EntityStatus)> { In(organizationId) };
                if (secondOrganization is not null && produced % 11 == 5)
                {
                    memberships.Add(In(secondOrganization, secondActive));
                }

                people.Add(new Person(userId, $"{firstName} {lastName}", disabled ? EntityStatus.Disabled : EntityStatus.Active, memberships,
                    disabled ? "Disabled staff account" : memberships.Count > 1 ? $"Staff, member of {organizationId} and {secondOrganization}" : "Staff"));
                produced++;
            }
        }

        Generate(OrgA, GeorgianFirst, GeorgianLast, 50, 7, OrgTurkey, secondActive: true);
        Generate(OrgB, EuropeanFirst, EuropeanLast, 34, 5, OrgAzerbaijan, secondActive: false);
        Generate(OrgArmenia, ArmenianFirst, ArmenianLast, 26, 5, OrgA, secondActive: true);
        Generate(OrgAzerbaijan, AzerbaijaniFirst, AzerbaijaniLast, 26, 7, null, secondActive: false);
        Generate(OrgTurkey, TurkishFirst, TurkishLast, 30, 5, OrgB, secondActive: true);
        Generate(OrgArchive, GeorgianFirst, GeorgianLast, 6, 11, null, secondActive: false);

        return people;
    }

    private static string Slug(string name) => name.ToLowerInvariant();

    // ---- derived tables ------------------------------------------------------------------------

    public static IReadOnlyList<Person> People { get; } = [.. Named, .. Staff];

    public static IReadOnlyList<User> Users => [.. People.Select(person => new User(person.UserId, person.DisplayName, person.Status))];

    public static IReadOnlyList<OrganizationMembership> Memberships =>
    [
        .. People.SelectMany(person => person.Memberships.Select(membership =>
            new OrganizationMembership(MembershipId(person.UserId, membership.OrganizationId), person.UserId, membership.OrganizationId, membership.Status)))
    ];

    /// <summary>The membership identifier convention of the extended dataset: <c>mem-&lt;user slug&gt;-&lt;organization suffix&gt;</c>.</summary>
    public static string MembershipId(string userId, string organizationId)
        => $"mem-{userId["user-".Length..]}-{organizationId["org-".Length..]}";

    /// <summary>Staff with an active membership of the organization, in dataset order.</summary>
    public static IReadOnlyList<string> StaffOf(string organizationId)
        => [.. Staff.Where(person => person.Memberships.Any(m => m.OrganizationId == organizationId && m.Status == EntityStatus.Active)).Select(person => person.UserId)];

    /// <summary>Active staff of the organization whose own account is active — the people a group can usefully hold.</summary>
    public static IReadOnlyList<string> ActiveStaffOf(string organizationId)
        => [.. Staff.Where(person => person.Status == EntityStatus.Active && person.Memberships.Any(m => m.OrganizationId == organizationId && m.Status == EntityStatus.Active)).Select(person => person.UserId)];

    public static Person Find(string userId) => People.Single(person => person.UserId == userId);
}
