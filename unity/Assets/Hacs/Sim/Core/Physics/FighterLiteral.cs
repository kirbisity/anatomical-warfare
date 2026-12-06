// Slice C7.1: the keys of createFighter's literal (src/physics.js:162-286) in its order, and which of them it sets to undefined, read off the
// source (276 keys, 222 undefined). A fighter's key log (E4b) starts as this literal.
using Hacs.Sim.Engine;

namespace Hacs.Sim.Physics
{
    internal static class FighterLiteral
    {
        /// <summary>Every key of the literal, in its order.</summary>
        private const string Keys =
            "id,corner,body,x,v,prev,invMass,radius,constraints,root,rootVelocity,yaw,move,intent,desired,targets,feet,hitAt,life,state," +
            "motorScale,stun,stagger,staggerFor,dazed,dazedFor,downTimer,stamina,bank,concussion,knockdowns,injuries,mixed,footStyle,style," +
            "punch,cooldown,guardHigh,slip,defence,rush,clinch,legDamage,damage,damageVersion,broken,limp,knock,stats,contacts,shield,weapon," +
            "offWeapon,arena,slot,formation,inFront,wing,shieldPose,shieldOpen,strafe,running,aimAt,focus,goTo,nearestFoe,committed,holdFire," +
            "heldAnnounced,pinClock,hurt,hurtFor,weave,carry,detail,unposedAt,poseVelocity,poseOverlapAt,capsuleCache,limitStep,reachBound," +
            "crashDv,underStyle,runsUnder,stillFor,outFor,atLimits,strain,trauma,traumaDue,lastHitBy,lastWoundedBy,bleed,bloodLost,gunshot," +
            "swappedAt,relievedAt,lean,burning,flameFright,loosed,reloading,pickup,pin,finisher,lowStrike,focusAny,rise,triedRise,riseBudget," +
            "restAt,restFor,temperament,seenPunch,reactAt,reacted,stowed,sidearmDrawn,saddleDrawn,bladeMet,severed,severedCapsules," +
            "stumbleUntil,pendingArm,vessels,maimShock,maimShockAt,maimFeltAt,cutParts,limbCuts,trunkCut,halves,fractured,groundFight,diedAt," +
            "mixFor,slipSide,crawling,crawlPhase,crawlTurn,wornStandard,panicked,panics,goneAt,calmFor,shakyUntil,steadyUntil,paired,couched," +
            "net,netted,caught,holding,fellIn,aiOwed,aiEventCursor,aiPickupFor,aiConfidence,adrenaline,fear,artEventCursor,artCharged," +
            "throwable,throwing,beltPistol,pistolling,gunCrew,exposure,climbing,ladderPost,rally,aiRetargetAt,aiCombo,aiComboStep,aiComboZone," +
            "aiStrategy,aiStrategyFor,aiStrategySince,aiPressure,aiCadence,aiBreather,aiLastGap,aiLastHit,aiBurst,aiRoom,aiGuardSeen," +
            "aiPunished,aiFelt,aiDealt,aiCrawlAge,aiCrawlTo,aiEscapeAge,aiEscape,arrows,rounds,holdingShot,aiFleeing,aiFleeSince,aiCharge," +
            "mount,quad,display,displayAt,rideYaw,lift,carrier,faceAt,handsDown,pain,cuts,ease,dormant,air,landedAt,spawn,jump,jumpReadyAt," +
            "jumpBody,jumpLandedAt,landBruise,crossing,crossed,crossingOwed,tending,worn,unawareUntil,player,overdraw,underFireAt,faintDue," +
            "fainted,blackout,faintGrace,suppressed,suppressedAt,flinch,flinchFor,volleyShock,volleyShockAt,riseTries,floored,crawlWeak," +
            "crawlRetryAt,wobble,helmetOff,recoilUntil,press,groundSlope,hesitant,contactAt,rage,crawlChosen,runMode,runPose,runSlope,turn," +
            "yawWas,gaitBody,gaitAlong,gaitAccel,gaitCarry,walkSpeed,gaitWanted,gaitRun,gaitRunShare,gaitSway,gaitList,gaitHead,gaitLanded," +
            "guardHeld,guardUntil,guardLinger,blowRead,windDebt,heat,limbCache";

        /// <summary>The keys the literal sets to undefined.</summary>
        private const string Undefined =
            "shield,weapon,offWeapon,arena,slot,formation,inFront,wing,shieldPose,shieldOpen,strafe,running,aimAt,focus,goTo,nearestFoe," +
            "committed,holdFire,heldAnnounced,pinClock,hurt,hurtFor,weave,carry,detail,unposedAt,poseVelocity,poseOverlapAt,capsuleCache," +
            "limitStep,reachBound,crashDv,underStyle,runsUnder,stillFor,outFor,atLimits,strain,trauma,traumaDue,lastHitBy,lastWoundedBy,bleed," +
            "bloodLost,gunshot,swappedAt,relievedAt,lean,burning,flameFright,loosed,reloading,pickup,pin,finisher,lowStrike,focusAny,rise," +
            "triedRise,riseBudget,restAt,restFor,temperament,seenPunch,reactAt,reacted,sidearmDrawn,saddleDrawn,bladeMet,severed," +
            "severedCapsules,stumbleUntil,pendingArm,vessels,maimShock,maimShockAt,maimFeltAt,cutParts,limbCuts,trunkCut,halves,fractured," +
            "groundFight,diedAt,mixFor,slipSide,crawling,crawlPhase,crawlTurn,wornStandard,panicked,panics,goneAt,calmFor,shakyUntil," +
            "steadyUntil,paired,couched,net,netted,caught,holding,fellIn,aiOwed,aiEventCursor,aiPickupFor,aiConfidence,adrenaline,fear," +
            "artEventCursor,artCharged,throwable,throwing,beltPistol,pistolling,gunCrew,exposure,climbing,ladderPost,rally,aiRetargetAt," +
            "aiCombo,aiComboStep,aiComboZone,aiStrategy,aiStrategyFor,aiStrategySince,aiPressure,aiCadence,aiBreather,aiLastGap,aiLastHit," +
            "aiBurst,aiGuardSeen,aiPunished,aiFelt,aiDealt,aiCrawlAge,aiCrawlTo,aiEscapeAge,aiEscape,arrows,rounds,holdingShot,aiFleeing," +
            "aiFleeSince,aiCharge,mount,quad,display,displayAt,rideYaw,lift,carrier,faceAt,handsDown,pain,cuts,ease,dormant,air,landedAt,spawn," +
            "jump,jumpReadyAt,jumpBody,jumpLandedAt,landBruise,crossing,crossed,crossingOwed,tending,worn,unawareUntil,player,overdraw," +
            "underFireAt,faintDue,fainted,blackout,faintGrace,suppressed,suppressedAt,flinch,flinchFor,volleyShock,volleyShockAt,riseTries," +
            "floored,crawlWeak,crawlRetryAt,wobble,helmetOff,recoilUntil,press,groundSlope,hesitant,contactAt,rage,crawlChosen,runMode,runPose," +
            "runSlope,turn,yawWas,gaitBody,gaitAlong,gaitAccel,gaitCarry,walkSpeed,gaitWanted,gaitRun,gaitRunShare,gaitSway,gaitList,gaitHead," +
            "gaitLanded,guardHeld,guardUntil,guardLinger,blowRead,limbCache";

        /// <summary>The fighter's key log as the literal leaves it: every key, in order, undefined where the literal says.</summary>
        public static void Log(Fighter fighter)
        {
            string[] keys = Keys.Split(',');
            var undefinedKeys = new Foundation.OrderedSet<string>();
            string[] undefinedList = Undefined.Split(',');
            for (int i = 0; i < undefinedList.Length; i++) undefinedKeys.Add(undefinedList[i]);
            var log = (IJsKeyLogged)fighter;
            for (int i = 0; i < keys.Length; i++)
            {
                if (undefinedKeys.Contains(keys[i])) log.JsSetUndefined(keys[i]);
                else log.JsSet(keys[i]);
            }
        }
    }
}
