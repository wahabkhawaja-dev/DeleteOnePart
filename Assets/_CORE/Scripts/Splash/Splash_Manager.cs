using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Splash_Manager : MonoBehaviour
{
    [SerializeField] float loadingTime=5;
    [SerializeField] RectTransform loadingBar;
    // Start is called before the first frame update
    void Start()
    {
        loadingBar.DOScaleX(1f, loadingTime);
        StartCoroutine(LoadScene());
    }

   IEnumerator LoadScene() 
    {
        yield return new WaitForSeconds(loadingTime);
        SceneManager.LoadScene(1);
    }
}
