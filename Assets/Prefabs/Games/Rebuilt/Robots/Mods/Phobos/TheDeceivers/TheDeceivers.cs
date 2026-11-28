using Games.Rebuilt.Robots;
using Games.Rebuilt.Components;
using MoSimLib;
using RobotFramework.Components;
using RobotFramework.Controllers.PidSystems;
using RobotFramework.Enums;
using UnityEngine;

public class TheDeceivers : RebuiltTurretRobot
{
    // Joints and rollers: add serialized turret / hood / intake / shooter references here.
    [System.Serializable]
    private class RollerSet
    {
        public RollerGroup rollers;
        [Tooltip("Multiplied by the subsystem RPM. Use -1 to spin the other way, 0.5 for half speed.")]
        public float scale = 1f;
    }

    [Header("Rollers")]
    [SerializeField] private RollerGroup intakeRollers;
    [SerializeField] private RollerSet[] indexerSets;
    [SerializeField] private RollerSet[] feederSets;
    [SerializeField] private RollerSet[] shooterSets;

    [Header("Roller RPM")]
    [SerializeField] private float intakeRpm = 500f;
    [SerializeField] private float indexerRpm = 800f;
    [SerializeField] private float feederRpm = 500f;

    [Header("Flywheel Interpolation")]
    [SerializeField] private RebuiltInterpolation allianceZoneFlywheelInterpolation;
    [SerializeField] private RebuiltInterpolation passZoneFlywheelInterpolation;

    [Header("Joints")] 
    [SerializeField] private GenericTurret turret;
    [SerializeField] private GenericJoint hood;
    [SerializeField] private GenericJoint intakeSlide;
    [SerializeField] private GenericJoint intakeArm;   // intakePivot
    [SerializeField] private GenericJoint intakeBar;
    
    [Header("PID")] 
    [SerializeField] private PidConstants turretPID;
    [SerializeField] private PidConstants hoodPid;
    [SerializeField] private PidConstants intakeSlidePid;
    [SerializeField] private PidConstants intakeArmPid;
    [SerializeField] private PidConstants intakeBarPid;

    [Header("Hood Interpolation")]
    [SerializeField] private RebuiltInterpolation allianceZoneHoodInterpolation;
    [SerializeField] private RebuiltInterpolation passZoneHoodInterpolation;

    [Header("Intake Travel (inches)")]
    [SerializeField] private float intakeSpeedInPerSec = 20f;
    [SerializeField] private AnimationCurve armAngleBySlide = AnimationCurve.Linear(-12f, 0f, 0f, 80f);
    [SerializeField] private AnimationCurve barAngleBySlide = AnimationCurve.Linear(-12f, 0f, 0f, -60f);
    [SerializeField] private float slideSign = 1f;   // flip to -1 if the reading goes the wrong way
    private Vector3 slideStartLocal;
    // PIDs and mechanism values: add serialized tuning fields here.

    // Runtime state: add mechanism targets and toggles here.
    // swmRef, swmSettings, rb, and driveController are inherited.
    private float hoodTarget;
    private float intakeTarget;
    private float intakeCommand;
    private bool runIntake, runIndexer, runFeeder;
    private float shooterRpmTarget;

    private void SetRollers(RollerSet[] sets, float rpm)
    {
        foreach (RollerSet s in sets)
        {
            if (s.rollers != null) s.rollers.SetRpm(rpm * s.scale);
        }
    }
    
    private float GetSlideInches()
    {
        Vector3 delta = intakeSlide.transform.localPosition - slideStartLocal;
        return Vector3.Dot(delta, Vector3.forward) * 39.37f * slideSign;
    }

    protected override void Init()
    {
        base.Init();

        turret.SetPid(turretPID);
        hood.SetPid(hoodPid);
        intakeSlide.SetPid(intakeSlidePid);
        intakeArm.SetPid(intakeArmPid);
        intakeBar.SetPid(intakeBarPid);

        slideStartLocal = intakeSlide.transform.localPosition;

        hoodTarget = 0f;
        intakeTarget = -12f;
        intakeCommand = intakeTarget; 

        allianceZoneHoodInterpolation.Initialize(this);
        passZoneHoodInterpolation.Initialize(this);

        Scheduler.AddLateRecursive(UpdatePid);
        Scheduler.AddSubsystems(UpdateJoints);
        Scheduler.AddProtectedSystem(UpdateTarget);
        Scheduler.AddSubsystems(UpdateRollers);

        intakeRollers.SetRpm(0f);
        SetRollers(indexerSets, 0f);
        SetRollers(feederSets, 0f);
        SetRollers(shooterSets, 0f);

        allianceZoneFlywheelInterpolation.Initialize(this);
        passZoneFlywheelInterpolation.Initialize(this);
    }

    private void UpdatePid()
    {
        // TODO: Update each joint's PID constants for live tuning.
        hood.UpdatePid(hoodPid);
        intakeSlide.UpdatePid(intakeSlidePid);
        intakeArm.UpdatePid(intakeArmPid);
        intakeBar.UpdatePid(intakeBarPid);
    }

    private void UpdateJoints()
    {
        // TODO: Apply mechanism targets to the joints.
        turret.Align(RotateAction.ReadValue<float>());
        float err = turret.GetError();
        // Debug.Log($"turret error: {err}");
    }

    private void UpdateRollers()
    {
        intakeRollers.SetRpm(runIntake ? intakeRpm : 0f);
        SetRollers(indexerSets, runIndexer ? indexerRpm : 0f);
        SetRollers(feederSets,  runFeeder  ? feederRpm  : 0f);
        SetRollers(shooterSets, shooterRpmTarget);
    }

    protected override void HandleSwm()
    {
        // Assign the inherited swmRef (with a parent) and swmSettings in the Inspector.
        // SOTMSettings is a struct; only the Rigidbody and Transform references can be null.
        if (rb != null && swmRef != null && swmRef.parent != null)
        {
            base.HandleSwm();
        }
    }

    protected override void AllianceZone()
    {
        // TODO: Aim the turret / hood at the hub and choose shooter speed.
        // Debug.Log("AllianceZone called");
        turret.SetDefaultMap(GenericTurret.DefaultMap.Hub);
        allianceZoneHoodInterpolation.SetDefaultMap(DefaultMap.Hub);

        if (OuttakeAction)
        {
            hoodTarget = allianceZoneHoodInterpolation.Interpolate();
            allianceZoneFlywheelInterpolation.SetDefaultMap(DefaultMap.Hub);
            shooterRpmTarget = allianceZoneFlywheelInterpolation.Interpolate();
        }
        else
        {
            hoodTarget = 0;
            shooterRpmTarget = 0f;
        }
    }

    protected override void NeutralZone()
    {
        // TODO: Choose a pass target, turret / hood targets, and shooter speed.
        // Debug.Log("NeutralZone called");
        turret.SetPassMapClosest();
        passZoneHoodInterpolation.SetPassMapClosest();

        if (OuttakeAction)
        {
            hoodTarget = passZoneHoodInterpolation.Interpolate();
            passZoneFlywheelInterpolation.SetPassMapClosest();
            shooterRpmTarget = passZoneFlywheelInterpolation.Interpolate();
        }
        else
        {
            hoodTarget = 0f;
            shooterRpmTarget = 0f;
        }
    }

    protected override void Intaking()
    {
        // TODO: Run the intake and indexer without feeding the shooter.
        if (IntakeAction) intakeTarget = 0f;
        runIntake = true; runIndexer = true; runFeeder = false;
    }

    protected override void IntakingAndShooting()
    {
        // TODO: Run the intake, indexer, and shooter feed together.
        runIntake = true; runIndexer = true; runFeeder = true;
    }

    protected override void Shooting()
    {
        // TODO: Feed fuel into the shooter.
        runIntake = false; runIndexer = true; runFeeder = true;
        
    }

    private void UpdateTarget()
    {
      hood.SetTargetAngle(hoodTarget).withAxis(JointAxis.Z);

      intakeCommand = Mathf.MoveTowards(intakeCommand, intakeTarget,
        intakeSpeedInPerSec * Time.fixedDeltaTime);

    float slideInches = GetSlideInches();

    intakeSlide.SetLinearTarget(intakeTarget).withAxis(JointAxis.Z).flipDirection();
    intakeArm.SetTargetAngle(armAngleBySlide.Evaluate(intakeCommand)).withAxis(JointAxis.X).flipDirection();
    intakeBar.SetTargetAngle(barAngleBySlide.Evaluate(intakeCommand)).withAxis(JointAxis.X).flipDirection();
    }  

    protected override void Idling()
    {
        // TODO: Stop feeding and choose idle roller behavior.
        hoodTarget = 0f;
        runIntake = false; runIndexer = false; runFeeder = false;
    }

    protected override bool Aligned()
    {
        // TODO: Return whether turret / hood alignment and flywheel speed permit shooting.
        return Mathf.Abs(turret.GetError()) < 5;
    }
}
