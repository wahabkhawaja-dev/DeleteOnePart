using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Complete_Controller : MonoBehaviour
{
    public void Next() 
    {
        Game_Manager.instance.ui_Manager.Next();
    }
}
